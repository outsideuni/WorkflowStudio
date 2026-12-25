using System;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.Wave;

/// <summary>Records system audio or the microphone to a WAV file through WASAPI.</summary>
internal sealed class AudioTrack : IDisposable
{
    private readonly MMDevice device;
    private readonly WasapiCapture capture;
    private readonly WasapiOut silence;
    private readonly WaveFileWriter writer;
    private readonly TaskCompletionSource<Exception> stopped = new TaskCompletionSource<Exception>();
    private bool started;
    private bool disposed;
    private double? firstSample;

    internal double StartOffset { get { return firstSample.GetValueOrDefault(); } }
    internal bool HasSamples { get { return firstSample.HasValue; } }

    internal AudioTrack(string path, bool systemSound, Func<double> time)
    {
        try
        {
            using (var devices = new MMDeviceEnumerator())
                device = devices.GetDefaultAudioEndpoint(systemSound ? DataFlow.Render : DataFlow.Capture, Role.Multimedia);
            if (systemSound)
            {
                capture = new WasapiLoopbackCapture(device);
                // Loopback only delivers data while something is playing. Silence keeps the stream running.
                silence = new WasapiOut(device, AudioClientShareMode.Shared, true, 30);
                silence.Init(new SilenceProvider(capture.WaveFormat));
            }
            else
            {
                capture = new WasapiCapture(device, true, 30);
            }
            writer = new WaveFileWriter(path, capture.WaveFormat);
            capture.DataAvailable += delegate(object sender, WaveInEventArgs args)
            {
                if (args.BytesRecorded == 0) return;
                if (!firstSample.HasValue)
                    firstSample = time() - args.BytesRecorded / (double)writer.WaveFormat.AverageBytesPerSecond;
                writer.Write(args.Buffer, 0, args.BytesRecorded);
            };
            capture.RecordingStopped += delegate(object sender, StoppedEventArgs args) { stopped.TrySetResult(args.Exception); };
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal void Start()
    {
        capture.StartRecording();
        started = true;
        if (silence != null) silence.Play();
    }

    internal async Task<Exception> StopAsync()
    {
        if (!started) return null;
        capture.StopRecording();
        Exception error = await stopped.Task;
        Dispose();
        return error;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (capture != null) capture.Dispose();
        if (silence != null) silence.Dispose();
        if (writer != null) writer.Dispose();
        if (device != null) device.Dispose();
    }
}
