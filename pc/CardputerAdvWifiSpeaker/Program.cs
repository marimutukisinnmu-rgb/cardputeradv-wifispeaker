using NAudio.Wave;

Console.WriteLine("====================================");
Console.WriteLine(" CardputerAdv Wi-Fi Speaker");
Console.WriteLine(" WASAPI Recording Test");
Console.WriteLine("====================================");
Console.WriteLine();

using var capture = new WasapiLoopbackCapture();
using var stopped = new ManualResetEventSlim(false);

var format = capture.WaveFormat;
var outputPath = Path.Combine(Environment.CurrentDirectory, "recording.wav");

Console.WriteLine("[Audio Format]");
Console.WriteLine($"Sample Rate : {format.SampleRate} Hz");
Console.WriteLine($"Channels    : {format.Channels}");
Console.WriteLine($"Bits        : {format.BitsPerSample}");
Console.WriteLine($"Encoding    : {format.Encoding}");
Console.WriteLine($"Block Align : {format.BlockAlign}");
Console.WriteLine($"Byte Rate   : {format.AverageBytesPerSecond} bytes/sec");
Console.WriteLine();
Console.WriteLine($"Output      : {outputPath}");
Console.WriteLine();

long totalBytes = 0;
long callbackCount = 0;
var lastReport = DateTime.UtcNow;

capture.DataAvailable += (_, eventArgs) =>
{
    writer.Write(eventArgs.Buffer, 0, eventArgs.BytesRecorded);
    totalBytes += eventArgs.BytesRecorded;
    callbackCount++;

    var now = DateTime.UtcNow;
    if ((now - lastReport).TotalSeconds >= 1)
    {
        Console.WriteLine(
            $"Recorded: {totalBytes:N0} bytes | Callbacks: {callbackCount:N0}");
        lastReport = now;
    }
};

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
    using (var writer = new WaveFileWriter(outputPath, format))
    {
        capture.DataAvailable += (_, eventArgs) =>
        {
            writer.Write(eventArgs.Buffer, 0, eventArgs.BytesRecorded);
            totalBytes += eventArgs.BytesRecorded;
            callbackCount++;

            var now = DateTime.UtcNow;
            if ((now - lastReport).TotalSeconds >= 1)
            {
                Console.WriteLine(
                    $"Recorded: {totalBytes:N0} bytes | Callbacks: {callbackCount:N0}");
                lastReport = now;
            }
        };

        capture.StartRecording();

        Console.WriteLine("[Recording]");
        Console.WriteLine("Play audio on this PC to record it.");
        Console.WriteLine("Press ENTER to stop recording.");
        Console.WriteLine();

        Console.ReadLine();

        capture.StopRecording();
        stopped.Wait(TimeSpan.FromSeconds(5));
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
Console.WriteLine($"Total recorded: {totalBytes:N0} bytes");
Console.WriteLine($"Saved WAV: {outputPath}");

return 0;
