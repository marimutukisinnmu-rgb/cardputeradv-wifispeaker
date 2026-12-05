using NAudio.Wave;

Console.WriteLine("====================================");
Console.WriteLine(" CardputerAdv Wi-Fi Speaker");
Console.WriteLine(" WASAPI Loopback Capture Test");
Console.WriteLine("====================================");
Console.WriteLine();

using var capture = new WasapiLoopbackCapture();
using var stopped = new ManualResetEventSlim(false);

var format = capture.WaveFormat;

Console.WriteLine("[Audio Format]");
Console.WriteLine($"Sample Rate : {format.SampleRate} Hz");
Console.WriteLine($"Channels    : {format.Channels}");
Console.WriteLine($"Bits        : {format.BitsPerSample}");
Console.WriteLine($"Encoding    : {format.Encoding}");
Console.WriteLine($"Block Align : {format.BlockAlign}");
Console.WriteLine($"Byte Rate   : {format.AverageBytesPerSecond} bytes/sec");
Console.WriteLine();

long totalBytes = 0;
long callbackCount = 0;
var lastReport = DateTime.UtcNow;

capture.DataAvailable += (_, eventArgs) =>
{
    totalBytes += eventArgs.BytesRecorded;
    callbackCount++;

    var now = DateTime.UtcNow;
    if ((now - lastReport).TotalSeconds < 1)
    {
        return;
    }

    Console.WriteLine($"Captured: {totalBytes:N0} bytes | Callbacks: {callbackCount:N0}");
    lastReport = now;
};

capture.RecordingStopped += (_, eventArgs) =>
{
    if (eventArgs.Exception is not null)
    {
        Console.Error.WriteLine($"Capture error: {eventArgs.Exception}");
    }

    stopped.Set();
};

try
{
    capture.StartRecording();

    Console.WriteLine("[Capture]");
    Console.WriteLine("WASAPI loopback capture started.");
    Console.WriteLine("Play audio on this PC to see the captured byte count.");
    Console.WriteLine("Press ENTER to stop.");
    Console.WriteLine();

    Console.ReadLine();

    capture.StopRecording();
    stopped.Wait(TimeSpan.FromSeconds(3));
}
catch (Exception exception)
{
    Console.Error.WriteLine();
    Console.Error.WriteLine("[ERROR]");
    Console.Error.WriteLine(exception);
    return 1;
}

Console.WriteLine();
Console.WriteLine($"Total captured: {totalBytes:N0} bytes");
Console.WriteLine("Test finished.");

return 0;
