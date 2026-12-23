using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

/// <summary>Eine Desktopaufnahme: FFmpeg für das Bild, WASAPI für den Ton, Mausklicks als Untertitelspur.</summary>
internal sealed class Recording
{
    private const int LeftDown = 0x0201;
    private const int RightDown = 0x0204;
    private const int MiddleDown = 0x0207;
    private const int ExtraDown = 0x020B;

    private struct Click
    {
        public Point Point;
        public int Button;
        public double Time;
    }

    private readonly string ffmpeg;
    private readonly string folder;
    private readonly string draft;
    private readonly string name;
    private readonly Rectangle desktop;
    private readonly List<Click> clicks = new List<Click>();
    private readonly Func<Point, bool> ignoreClick;
    private readonly Stopwatch clock = new Stopwatch();
    private readonly Native.MouseProcedure mouseCallback;
    private Process video;
    private Task<string> videoLog;
    private IntPtr hook;
    private AudioTrack microphoneTrack;
    private AudioTrack systemTrack;
    private double clockEpoch;
    private double videoStart;

    internal string Draft { get { return draft; } }
    internal TimeSpan Elapsed { get { return clock.Elapsed; } }
    internal bool CaptureEnded { get { return video != null && video.HasExited; } }
    private string VideoPath { get { return Path.Combine(folder, name + ".mp4"); } }

    internal Recording(string ffmpeg, string root, Func<Point, bool> ignoreClick)
    {
        this.ffmpeg = ffmpeg;
        this.ignoreClick = ignoreClick;
        folder = root;
        name = "Workflow_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff", CultureInfo.InvariantCulture);
        draft = Path.Combine(folder, name + "_Rohaufnahme");
        desktop = SystemInformation.VirtualScreen;
        mouseCallback = OnMouse;
    }

    internal void Start(bool microphone)
    {
        Directory.CreateDirectory(draft);
        try
        {
            Func<double> time = delegate { return clock.Elapsed.TotalSeconds; };
            systemTrack = new AudioTrack(Path.Combine(draft, "system.wav"), true, time);
            if (microphone) microphoneTrack = new AudioTrack(Path.Combine(draft, "stimme.wav"), false, time);
            hook = Native.SetWindowsHookEx(Native.WhMouseLowLevel, mouseCallback, Native.GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) throw new Win32Exception();
            clockEpoch = (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
            clock.Start();
            systemTrack.Start();
            if (microphoneTrack != null) microphoneTrack.Start();
            video = StartProcess("-hide_banner -nostats -f gdigrab -framerate 30 -draw_mouse 1 -i desktop -vf pad=ceil(iw/2)*2:ceil(ih/2)*2 -c:v libx264 -preset ultrafast -crf 17 -pix_fmt yuv420p bild.mkv", true);
            videoLog = video.StandardError.ReadToEndAsync();
        }
        catch
        {
            ReleaseMouseHook();
            if (microphoneTrack != null) microphoneTrack.Dispose();
            if (systemTrack != null) systemTrack.Dispose();
            if (video != null)
            {
                if (!video.HasExited) video.Kill();
                video.Dispose();
            }
            throw;
        }
    }

    /// <summary>Beendet die Aufnahme und exportiert das MP4. Liefert Warnungen zum Ton oder null.</summary>
    internal async Task<string> FinishAsync()
    {
        clock.Stop();
        ReleaseMouseHook();
        Task<Exception> systemStopped = systemTrack.StopAsync();
        Task<Exception> microphoneStopped = microphoneTrack != null ? microphoneTrack.StopAsync() : Task.FromResult<Exception>(null);
        if (!video.HasExited)
        {
            try
            {
                await video.StandardInput.WriteLineAsync("q");
            }
            catch (IOException)
            {
                // FFmpeg hat sich in der Zwischenzeit selbst beendet.
            }
        }

        var warnings = new List<string>();
        bool systemAudio = CheckAudio(systemTrack, await systemStopped, "Systemton", warnings);
        bool microphoneAudio = microphoneTrack != null && CheckAudio(microphoneTrack, await microphoneStopped, "Mikrofon", warnings);

        try
        {
            if (!await Task.Run(() => video.WaitForExit(15000)))
            {
                video.Kill();
                throw new InvalidOperationException("Die Bildschirmaufnahme konnte nicht sauber beendet werden.");
            }
            string captureError = await videoLog;
            if (video.ExitCode != 0) throw new InvalidOperationException(captureError);

            Match start = Regex.Match(captureError, @"Duration: N/A, start: (\d+\.\d+)");
            double timestamp;
            if (start.Success && Double.TryParse(start.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out timestamp))
            {
                double offset = timestamp - clockEpoch;
                if (offset >= 0 && offset <= clock.Elapsed.TotalSeconds) videoStart = offset;
            }
        }
        finally
        {
            video.Dispose();
        }

        bool markers = clicks.Count > 0;
        if (markers) WriteMarkers();

        string arguments = "-hide_banner -loglevel error -i bild.mkv ";
        var filters = new List<string>();
        if (systemAudio)
        {
            arguments += "-i system.wav ";
            filters.Add(AlignAudio(1, systemTrack));
        }
        if (microphoneAudio)
        {
            arguments += "-i stimme.wav ";
            filters.Add(AlignAudio(filters.Count + 1, microphoneTrack));
        }
        arguments += "-map 0:v:0 ";
        if (filters.Count > 0)
        {
            string mix = filters.Count == 2
                ? "[a1][a2]amix=inputs=2:duration=longest:normalize=0,alimiter=limit=0.95:level=false:latency=true,"
                : "[a1]";
            arguments += "-filter_complex \"" + String.Join(";", filters) + ";" + mix + "apad[mix]\" -map \"[mix]\" -c:a aac -b:a 192k -shortest ";
        }
        arguments += markers ? "-vf ass=markierungen.ass -c:v libx264 -preset veryfast -crf 18 " : "-c:v copy ";
        arguments += "-movflags +faststart aufnahme.mp4";

        using (Process export = StartProcess(arguments, false))
        {
            string error = await export.StandardError.ReadToEndAsync();
            await Task.Run(() => export.WaitForExit());
            if (export.ExitCode != 0) throw new InvalidOperationException(error);
        }

        File.Move(Path.Combine(draft, "aufnahme.mp4"), VideoPath);
        if (microphoneAudio) File.Move(Path.Combine(draft, "stimme.wav"), Path.Combine(folder, name + "_Stimme.wav"));
        if (warnings.Count > 0) return String.Join(Environment.NewLine, warnings);

        File.Delete(Path.Combine(draft, "bild.mkv"));
        File.Delete(Path.Combine(draft, "markierungen.ass"));
        File.Delete(Path.Combine(draft, "system.wav"));
        Directory.Delete(draft);
        return null;
    }

    internal static string LocateFfmpeg()
    {
        var folders = new[] { AppDomain.CurrentDomain.BaseDirectory }
            .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'));
        foreach (string entry in folders)
        {
            if (String.IsNullOrWhiteSpace(entry)) continue;
            string candidate = Path.Combine(entry.Trim().Trim('"'), "ffmpeg.exe");
            if (File.Exists(candidate)) return Path.GetFullPath(candidate);
        }
        throw new FileNotFoundException("FFmpeg fehlt. Lege ffmpeg.exe neben WorkflowStudio.exe oder füge FFmpeg zum PATH hinzu.");
    }

    private IntPtr OnMouse(int code, IntPtr message, IntPtr data)
    {
        int button = message.ToInt32();
        if (code >= 0 && clock.IsRunning
            && (button == LeftDown || button == RightDown || button == MiddleDown || button == ExtraDown))
        {
            Point point = Native.MousePoint(data);
            if (!ignoreClick(point))
                clicks.Add(new Click { Point = point, Button = button, Time = clock.Elapsed.TotalSeconds });
        }
        return Native.CallNextHookEx(hook, code, message, data);
    }

    private void ReleaseMouseHook()
    {
        if (hook == IntPtr.Zero) return;
        Native.UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
    }

    private Process StartProcess(string arguments, bool redirectInput)
    {
        return Process.Start(new ProcessStartInfo(ffmpeg, arguments)
        {
            WorkingDirectory = draft,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = redirectInput,
            RedirectStandardError = true
        });
    }

    private static bool CheckAudio(AudioTrack track, Exception error, string label, List<string> warnings)
    {
        if (error != null) warnings.Add(label + ": " + error.Message);
        else if (!track.HasSamples) warnings.Add(label + ": Keine Audiodaten empfangen.");
        return track.HasSamples;
    }

    private string AlignAudio(int input, AudioTrack track)
    {
        double offset = track.StartOffset - videoStart;
        string trim = Math.Max(0, -offset).ToString("0.000", CultureInfo.InvariantCulture);
        string delay = Math.Round(Math.Max(0, offset) * 1000).ToString(CultureInfo.InvariantCulture);
        return String.Format(CultureInfo.InvariantCulture,
            "[{0}:a]atrim=start={1},asetpts=PTS-STARTPTS,adelay={2}:all=1,aformat=sample_rates=48000:channel_layouts=stereo[a{0}]",
            input, trim, delay);
    }

    private void WriteMarkers()
    {
        int width = desktop.Width + desktop.Width % 2;
        int height = desktop.Height + desktop.Height % 2;
        using (var writer = new StreamWriter(Path.Combine(draft, "markierungen.ass")))
        {
            writer.WriteLine("[Script Info]\nScriptType: v4.00+\nPlayResX: {0}\nPlayResY: {1}\nWrapStyle: 2\n", width, height);
            writer.WriteLine("[V4+ Styles]\nFormat: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding");
            writer.WriteLine("Style: Click,Arial,20,&H2023E8FF,&H00000000,&H00201810,&H00000000,0,0,0,0,100,100,0,0,1,2,0,5,0,0,0,1");
            writer.WriteLine("\n[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text");
            foreach (Click click in clicks)
            {
                double time = click.Time - videoStart;
                if (time < 0) continue;
                string color = click.Button == LeftDown ? "23E8FF" : click.Button == RightDown ? "FFB45C" : "8AF080";
                writer.WriteLine(@"Dialogue: 1,{0},{1},Click,,0,0,0,,{{\an5\pos({2},{3})\1c&H{4}&\fad(0,210)\p1}}{5}",
                    AssTime(time), AssTime(time + 0.38), click.Point.X - desktop.Left, click.Point.Y - desktop.Top, color,
                    "m 0 18 b 0 8 8 0 18 0 b 28 0 36 8 36 18 b 36 28 28 36 18 36 b 8 36 0 28 0 18");
            }
        }
    }

    private static string AssTime(double seconds)
    {
        TimeSpan time = TimeSpan.FromMilliseconds(Math.Floor(seconds * 100) * 10);
        return String.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}.{3:00}",
            (int)time.TotalHours, time.Minutes, time.Seconds, time.Milliseconds / 10);
    }
}
