using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using System.Windows.Forms;

const int DefaultUdpPort = 5005;
const string DefaultDestinationIp = "192.168.4.1";

ApplicationConfiguration.Initialize();

string destinationIpText = args.Length >= 1 ? args[0] : DefaultDestinationIp;
int udpPort = DefaultUdpPort;

if (args.Length > 2
    || !IPAddress.TryParse(destinationIpText, out var destinationIp)
    || (args.Length == 2 && (!int.TryParse(args[1], out udpPort) || udpPort is < 1 or > 65535)))
{
    MessageBox.Show(
        "Usage: CardputerAdvWifiSpeaker [destination-ip] [udp-port]",
        "Invalid arguments",
        MessageBoxButtons.OK,
        MessageBoxIcon.Error);
    return;
}

Application.Run(new SpeakerForm(destinationIp!, udpPort));

sealed class SpeakerForm : Form
{
    private const int TargetSampleRate = 48_000;
    private const int TargetChannels = 2;
    private const int SequenceHeaderSize = sizeof(uint);
    private const int FramesPerPacket = 240; // 5 ms at 48 kHz
    private const int BytesPerFrame = TargetChannels * sizeof(short);
    private const int PayloadSize = FramesPerPacket * BytesPerFrame;
    private const int CaptureBufferMilliseconds = 20;
    private readonly IPEndPoint _destination;
    private readonly WasapiCapture _capture;
    private readonly UdpClient _udpClient = new();
    private readonly ManualResetEventSlim _stopped = new(false);
    private readonly TrackBar _volumeSlider = new()
    {
        Minimum = 0,
        Maximum = 100,
        Value = 100,
        TickFrequency = 10,
        SmallChange = 1,
        LargeChange = 5,
        Dock = DockStyle.Fill
    };
    private readonly Label _volumeLabel = new()
    {
        Text = "Volume: 100%",
        AutoSize = true,
        Anchor = AnchorStyles.Left
    };
    private readonly Label _statusLabel = new()
    {
        Text = "Ready",
        AutoSize = true,
        Anchor = AnchorStyles.Left
    };
    private readonly Label _statsLabel = new()
    {
        Text = "Packets: 0 | Audio sent: 0 bytes",
        AutoSize = true,
        Anchor = AnchorStyles.Left
    };
    private readonly Button _startButton = new()
    {
        Text = "Start sending",
        AutoSize = true
    };
    private readonly Button _stopButton = new()
    {
        Text = "Stop",
        AutoSize = true,
        Enabled = false
    };
    private readonly System.Windows.Forms.Timer _statsTimer = new()
    {
        Interval = 500
    };

    private float _volume = 1.0f;
    private byte[] _pending = Array.Empty<byte>();
    private uint _sequence;
    private long _inputBytes;
    private long _audioBytesSent;
    private long _packetsSent;
    private bool _recording;
    private bool _closing;

    public SpeakerForm(IPAddress destinationIp, int udpPort)
    {
        _destination = new IPEndPoint(destinationIp, udpPort);

        Text = "CardputerAdv Wi-Fi Speaker";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(520, 280);
        Size = new Size(620, 330);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;

        var loopbackDevice = WasapiLoopbackCapture.GetDefaultLoopbackCaptureDevice();
        _capture = new LowLatencyLoopbackCapture(loopbackDevice, CaptureBufferMilliseconds);

        var format = _capture.WaveFormat;
        var expectedFormat = format.SampleRate == TargetSampleRate
            && format.Channels == TargetChannels
            && format.BitsPerSample == 32
            && format.Encoding == WaveFormatEncoding.IeeeFloat;

        var destinationLabel = new Label
        {
            Text = $"Destination: {_destination}",
            AutoSize = true,
            Anchor = AnchorStyles.Left
        };
        var formatLabel = new Label
        {
            Text = $"Input: {format.SampleRate} Hz / {format.Channels} ch / {format.BitsPerSample}-bit {format.Encoding}",
            AutoSize = true,
            Anchor = AnchorStyles.Left
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 2,
            RowCount = 6
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(destinationLabel, 0, 0);
        layout.SetColumnSpan(destinationLabel, 2);
        layout.Controls.Add(formatLabel, 0, 1);
        layout.SetColumnSpan(formatLabel, 2);
        layout.Controls.Add(_volumeSlider, 0, 2);
        layout.Controls.Add(_volumeLabel, 1, 2);
        layout.Controls.Add(_statusLabel, 0, 3);
        layout.SetColumnSpan(_statusLabel, 2);
        layout.Controls.Add(_statsLabel, 0, 4);
        layout.SetColumnSpan(_statsLabel, 2);

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };
        buttons.Controls.Add(_startButton);
        buttons.Controls.Add(_stopButton);
        layout.Controls.Add(buttons, 0, 5);
        layout.SetColumnSpan(buttons, 2);
        Controls.Add(layout);

        _volumeSlider.ValueChanged += (_, _) =>
        {
            Volatile.Write(ref _volume, _volumeSlider.Value / 100.0f);
            _volumeLabel.Text = $"Volume: {_volumeSlider.Value}%";
        };

        _startButton.Click += (_, _) => StartSending();
        _stopButton.Click += (_, _) => StopSending();

        _capture.DataAvailable += OnDataAvailable;
        _capture.RecordingStopped += OnRecordingStopped;

        _statsTimer.Tick += (_, _) =>
        {
            _statsLabel.Text =
                $"Packets: {Interlocked.Read(ref _packetsSent):N0} | Audio sent: {Interlocked.Read(ref _audioBytesSent):N0} bytes";
        };
        _statsTimer.Start();

        if (!expectedFormat)
        {
            _statusLabel.Text = "Unsupported input format. Expected 48 kHz, stereo, IEEE Float32.";
            _startButton.Enabled = false;
        }
        else
        {
            _statusLabel.Text = $"Ready — WASAPI buffer requested: {CaptureBufferMilliseconds} ms";
        }

        FormClosing += (_, _) =>
        {
            _closing = true;
            _statsTimer.Stop();
            if (_recording)
            {
                StopSending();
            }
            _capture.Dispose();
            _udpClient.Dispose();
            _stopped.Dispose();
        };
    }

    private void StartSending()
    {
        if (_recording || _closing)
        {
            return;
        }

        _pending = Array.Empty<byte>();
        _sequence = 0;
        Interlocked.Exchange(ref _inputBytes, 0);
        Interlocked.Exchange(ref _audioBytesSent, 0);
        Interlocked.Exchange(ref _packetsSent, 0);
        _stopped.Reset();

        try
        {
            _capture.StartRecording();
            _recording = true;
            _startButton.Enabled = false;
            _stopButton.Enabled = true;
            _statusLabel.Text = $"Sending to {_destination} — play audio on Windows";
        }
        catch (Exception exception)
        {
            _statusLabel.Text = $"Start failed: {exception.Message}";
        }
    }

    private void StopSending()
    {
        if (!_recording)
        {
            return;
        }

        try
        {
            _capture.StopRecording();
            _stopped.Wait(TimeSpan.FromSeconds(3));
        }
        catch (Exception exception)
        {
            _statusLabel.Text = $"Stop failed: {exception.Message}";
        }
        finally
        {
            _recording = false;
            _startButton.Enabled = true;
            _stopButton.Enabled = false;
            if (!_closing)
            {
                _statusLabel.Text = "Stopped";
            }
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        _stopped.Set();

        if (e.Exception is not null && !IsDisposed && IsHandleCreated)
        {
            BeginInvoke(new Action(() => _statusLabel.Text = $"Capture error: {e.Exception.Message}"));
        }
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded == 0)
        {
            return;
        }

        if (e.BytesRecorded % sizeof(float) != 0)
        {
            return;
        }

        var gain = Volatile.Read(ref _volume);
        var pcm16 = new byte[e.BytesRecorded / sizeof(float) * sizeof(short)];

        for (int inputOffset = 0, outputOffset = 0;
             inputOffset < e.BytesRecorded;
             inputOffset += sizeof(float), outputOffset += sizeof(short))
        {
            var sample = BitConverter.ToSingle(e.Buffer, inputOffset);
            sample = Math.Clamp(sample * gain, -1.0f, 1.0f);

            var pcmSample = sample < 0
                ? (short)Math.Round(sample * 32768.0f)
                : (short)Math.Round(sample * 32767.0f);

            BinaryPrimitives.WriteInt16LittleEndian(
                pcm16.AsSpan(outputOffset, sizeof(short)),
                pcmSample);
        }

        Interlocked.Add(ref _inputBytes, e.BytesRecorded);

        var combined = new byte[_pending.Length + pcm16.Length];
        Buffer.BlockCopy(_pending, 0, combined, 0, _pending.Length);
        Buffer.BlockCopy(pcm16, 0, combined, _pending.Length, pcm16.Length);

        var offset = 0;
        while (combined.Length - offset >= PayloadSize)
        {
            var packet = new byte[SequenceHeaderSize + PayloadSize];
            BinaryPrimitives.WriteUInt32LittleEndian(
                packet.AsSpan(0, SequenceHeaderSize),
                _sequence);

            Buffer.BlockCopy(combined, offset, packet, SequenceHeaderSize, PayloadSize);

            try
            {
                _udpClient.Send(packet, packet.Length, _destination);
            }
            catch (Exception exception)
            {
                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke(new Action(() => _statusLabel.Text = $"UDP send error: {exception.Message}"));
                }
                return;
            }

            _sequence++;
            Interlocked.Increment(ref _packetsSent);
            Interlocked.Add(ref _audioBytesSent, PayloadSize);
            offset += PayloadSize;
        }

        var remaining = combined.Length - offset;
        _pending = new byte[remaining];
        if (remaining > 0)
        {
            Buffer.BlockCopy(combined, offset, _pending, 0, remaining);
        }
    }
}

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
