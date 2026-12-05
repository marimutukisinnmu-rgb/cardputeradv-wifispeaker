using NAudio.Wave;

const int targetSampleRate = 48_000;
const int targetChannels = 2;
const int targetBitsPerSample = 16;

Console.WriteLine("====================================");
Console.WriteLine(" CardputerAdv Wi-Fi Speaker");
Console.WriteLine(" PCM16 Conversion Test");
Console.WriteLine("====================================");
Console.WriteLine();

using var capture = new WasapiLoopbackCapture();
using var stopped = new ManualResetEventSlim(false);

var inputFormat = capture.WaveFormat;
var expectedInputFormat = inputFormat.SampleRate == targetSampleRate
    && inputFormat.Channels == targetChannels
    && inputFormat.BitsPerSample == 32
    && inputFormat.Encoding == WaveFormatEncoding.IeeeFloat;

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
        $"This test currently expects {targetSampleRate} Hz, {targetChannels}-channel IEEE Float32 input.");
    Console.Error.WriteLine("No recording was started. A format converter will be added if needed.");
    return 1;
}

var outputFormat = new WaveFormat(
    targetSampleRate,
    targetBitsPerSample,
    targetChannels);

var outputPath = Path.Combine(
    Environment.CurrentDirectory,
    "recording_pcm16.wav");

Console.WriteLine("[Output Audio Format]");
Console.WriteLine($"Sample Rate : {outputFormat.SampleRate} Hz");
Console.WriteLine($"Channels    : {outputFormat.Channels}");
Console.WriteLine($"Bits        : {outputFormat.BitsPerSample}");
Console.WriteLine("Encoding    : PCM");
Console.WriteLine();
Console.WriteLine($"Output      : {outputPath}");
Console.WriteLine();

long inputBytes = 0;
long outputBytes = 0;
long callbackCount = 0;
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
    using (var writer = new WaveFileWriter(outputPath, outputFormat))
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

            writer.Write(pcm16, 0, pcm16.Length);

            inputBytes += eventArgs.BytesRecorded;
            outputBytes += pcm16.Length;
            callbackCount++;

            var now = DateTime.UtcNow;
            if ((now - lastReport).TotalSeconds >= 1)
            {
                Console.WriteLine(
                    $"Input: {inputBytes:N0} bytes | PCM16: {outputBytes:N0} bytes | Callbacks: {callbackCount:N0}");
                lastReport = now;
            }
        };

        capture.StartRecording();

        Console.WriteLine("[Recording]");
        Console.WriteLine("Play audio on this PC to record it as PCM16.");
        Console.WriteLine("Press ENTER to stop recording.");
        Console.WriteLine();

        Console.ReadLine();

        capture.StopRecording();

        if (!stopped.Wait(TimeSpan.FromSeconds(5)))
        {
            throw new TimeoutException("Timed out while waiting for recording to stop.");
        }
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
Console.WriteLine($"Input recorded : {inputBytes:N0} bytes");
Console.WriteLine($"PCM16 written  : {outputBytes:N0} bytes");
Console.WriteLine($"Saved WAV      : {outputPath}");

return 0;
