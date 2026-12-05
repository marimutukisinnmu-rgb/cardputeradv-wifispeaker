using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using NAudio.CoreAudioApi;
using NAudio.Wave;

const int targetSampleRate = 48_000;
const int targetChannels = 2;
const int targetBitsPerSample = 16;
const int defaultUdpPort = 5005;
const string defaultDestinationIp = "192.168.4.1";
const int sequenceHeaderSize = sizeof(uint);
const int framesPerPacket = 240; // 5 ms at 48 kHz
const int bytesPerFrame = targetChannels * sizeof(short);
const int payloadSize = framesPerPacket * bytesPerFrame;
const int captureBufferMilliseconds = 20;

if (args.Length > 2)
{
    Console.Error.WriteLine("Usage: CardputerAdvWifiSpeaker [destination-ip] [udp-port]");
    return 2;
}

var destinationIpText = args.Length >= 1 ? args[0] : defaultDestinationIp;
var udpPort = defaultUdpPort;

if (!IPAddress.TryParse(destinationIpText, out var destinationIp))
{
    Console.Error.WriteLine($"Invalid destination IP address: {destinationIpText}");
    return 2;
}

if (args.Length == 2
    && (!int.TryParse(args[1], out udpPort) || udpPort is < 1 or > 65535))
{
    Console.Error.WriteLine($"Invalid UDP port: {args[1]}");
    return 2;
}

var destination = new IPEndPoint(destinationIp, udpPort);

Console.WriteLine("====================================");
Console.WriteLine(" CardputerAdv Wi-Fi Speaker");
Console.WriteLine(" UDP Sender");
Console.WriteLine("====================================");
Console.WriteLine();
Console.WriteLine("[Network]");
Console.WriteLine("1. Connect this PC to the CardputerSpeaker Wi-Fi network.");
Console.WriteLine($"2. Send audio to {destination}.");
Console.WriteLine();

var loopbackDevice = WasapiLoopbackCapture.GetDefaultLoopbackCaptureDevice();
using var capture = new LowLatencyLoopbackCapture(
    loopbackDevice,
    captureBufferMilliseconds);
using var stopped = new ManualResetEventSlim(false);
using var udpClient = new UdpClient();
var inputFormat = capture.WaveFormat;

var expectedInputFormat = inputFormat.SampleRate == targetSampleRate
    && inputFormat.Channels == targetChannels
    && inputFormat.BitsPerSample == 32
    && inputFormat.Encoding == WaveFormatEncoding.IeeeFloat;

Console.WriteLine($"Capture Buffer: {captureBufferMilliseconds} ms (requested)");
Console.WriteLine("[Input Audio Format]");
Console.WriteLine($"Sample Rate : {inputFormat.SampleRate} Hz");
Console.WriteLine($"Channels    : {inputFormat.Channels}");
Console.WriteLine($"Bits        : {inputFormat.BitsPerSample}");
Console.WriteLine($"Encoding    : {inputFormat.Encoding}");
Console.WriteLine();

if (!expectedInputFormat)
{
    Console.Error.WriteLine("[ERROR]");
    Console.Error.WriteLine(
        $"This test expects {targetSampleRate} Hz, {targetChannels}-channel IEEE Float32 input.");
    Console.Error.WriteLine("No UDP packets were sent.");
    return 1;
}

Console.WriteLine("[UDP]");
Console.WriteLine($"Destination : {destination}");
Console.WriteLine($"Payload     : {payloadSize} bytes (5 ms of PCM16 audio)");
Console.WriteLine("Packet      : 4-byte little-endian sequence + PCM16 payload");
Console.WriteLine();

long inputBytes = 0;
long audioBytesSent = 0;
long packetsSent = 0;
uint sequence = 0;
byte[] pending = Array.Empty<byte>();
var lastReport = DateTime.UtcNow;

capture.RecordingStopped += (_, eventArgs) =>
{
    if (eventArgs.Exception is not null)
    {
        Console.Error.WriteLine($"Recording error: {eventArgs.Exception}");
    }

    stopped.Set();
};

try
{
    capture.DataAvailable += (_, eventArgs) =>
    {
        if (eventArgs.BytesRecorded == 0)
        {
            return;
        }

        if (eventArgs.BytesRecorded % sizeof(float) != 0)
        {
            Console.Error.WriteLine("Received an incomplete Float32 sample.");
            return;
        }

        var pcm16 = new byte[eventArgs.BytesRecorded / sizeof(float) * sizeof(short)];

        for (int inputOffset = 0, outputOffset = 0;
             inputOffset < eventArgs.BytesRecorded;
             inputOffset += sizeof(float), outputOffset += sizeof(short))
        {
            var sample = BitConverter.ToSingle(eventArgs.Buffer, inputOffset);
            sample = Math.Clamp(sample, -1.0f, 1.0f);

            var pcmSample = sample < 0
                ? (short)Math.Round(sample * 32768.0f)
                : (short)Math.Round(sample * 32767.0f);

            var sampleBits = unchecked((ushort)pcmSample);
            pcm16[outputOffset] = (byte)(sampleBits & 0xFF);
            pcm16[outputOffset + 1] = (byte)(sampleBits >> 8);
        }

        inputBytes += eventArgs.BytesRecorded;

        var combined = new byte[pending.Length + pcm16.Length];
        Buffer.BlockCopy(pending, 0, combined, 0, pending.Length);
        Buffer.BlockCopy(pcm16, 0, combined, pending.Length, pcm16.Length);

        var offset = 0;
        while (combined.Length - offset >= payloadSize)
        {
            var packet = new byte[sequenceHeaderSize + payloadSize];
            BinaryPrimitives.WriteUInt32LittleEndian(
                packet.AsSpan(0, sequenceHeaderSize),
                sequence);

            Buffer.BlockCopy(
                combined,
                offset,
                packet,
                sequenceHeaderSize,
                payloadSize);

            try
            {
                udpClient.Send(packet, packet.Length, destination);
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"UDP send error: {exception.Message}");
                return;
            }

            sequence++;
            packetsSent++;
            audioBytesSent += payloadSize;
            offset += payloadSize;
        }

        var remaining = combined.Length - offset;
        pending = new byte[remaining];
        if (remaining > 0)
        {
            Buffer.BlockCopy(combined, offset, pending, 0, remaining);
        }

        var now = DateTime.UtcNow;
        if ((now - lastReport).TotalSeconds >= 1)
        {
            Console.WriteLine(
                $"UDP packets: {packetsSent:N0} | Audio sent: {audioBytesSent:N0} bytes");
            lastReport = now;
        }
    };

    capture.StartRecording();

    Console.WriteLine("[Sending]");
    Console.WriteLine("Play audio on this PC to send it to the Cardputer-Adv.");
    Console.WriteLine("Press ENTER to stop sending.");
    Console.WriteLine();

    Console.ReadLine();

    capture.StopRecording();

    if (!stopped.Wait(TimeSpan.FromSeconds(5)))
    {
        throw new TimeoutException("Timed out while waiting for recording to stop.");
    }
}
catch (Exception exception)
{
    Console.Error.WriteLine();
    Console.Error.WriteLine("[ERROR]");
    Console.Error.WriteLine(exception);
    return 1;
}

Console.WriteLine();
Console.WriteLine("[Finished]");
Console.WriteLine($"Input captured : {inputBytes:N0} bytes");
Console.WriteLine($"Audio sent     : {audioBytesSent:N0} bytes");
Console.WriteLine($"Packets sent   : {packetsSent:N0}");
Console.WriteLine($"Unsent tail    : {pending.Length} bytes (less than one packet)");

return 0;


// NAudio's standard WasapiLoopbackCapture constructor uses the default
// 100 ms WASAPI buffer. That batches audio into large bursts and adds latency.
// Use the protected 3-argument WasapiCapture constructor to request 20 ms,
// while retaining the loopback stream flag.
sealed class LowLatencyLoopbackCapture : WasapiCapture
{
    public LowLatencyLoopbackCapture(MMDevice device, int bufferMilliseconds)
        : base(device, true, bufferMilliseconds)
    {
    }

    protected override AudioClientStreamFlags GetAudioClientStreamFlags()
    {
        return AudioClientStreamFlags.Loopback | base.GetAudioClientStreamFlags();
    }
}
