using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Za = ZAudio.Player;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private bool zaVideoRequested;
    private DispatcherTimer? zaVideoTimer;
    private WriteableBitmap? zaVideoBitmap;
    private Za.VideoFrame? zaLastFrame;
    private long zaFrameGeneration = -1;
    private string zaCaption = "";
    private CancellationTokenSource? zaSubtitleRequest;
    private const int ZaMaxFrameBytes = 128 * 1024 * 1024;

    private void StartZaVideoPresentation()
    {
        if (zaVideoTimer == null)
        {
            zaVideoTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromMilliseconds(33) };
            zaVideoTimer.Tick += (_, _) => RenderZaVideo();
        }
        zaVideoTimer.Start();
        RenderZaVideo();
    }

    private void ClearZaVideoPresentation()
    {
        zaVideoTimer?.Stop();
        zaVideoRequested = false;
        var request = zaSubtitleRequest; zaSubtitleRequest = null; request?.Cancel();
        ResetZaFrame();
        zaFrameGeneration = -1;
    }

    private void ResetZaFrame()
    {
        if (ReferenceEquals(VideoSurface.Source, zaVideoBitmap)) VideoSurface.Source = null;
        zaVideoBitmap = null;
        zaLastFrame = null;
        zaCaption = "";
        videoWindow?.SetZaCaption("");
    }

    private void RenderZaVideo()
    {
        var p = zaPlayer;
        if (closing || !opened || !zaVideoRequested || p == null) return;
        try
        {
            // One coherent engine publication: never combine an old frame/caption with a new clock.
            var presentation = p.Presentation;
            var generation = presentation.Snapshot.Generation;
            if (generation != zaFrameGeneration) { ResetZaFrame(); zaFrameGeneration = generation; UpdateVideoWindow(); }
            var frame = presentation.Frame;
            if (frame != null && frame.Generation == generation && !ReferenceEquals(frame, zaLastFrame))
            {
                int width = frame.Width, height = frame.Height, stride = frame.Stride;
                long required = (long)stride * height;
                if (width <= 0 || height <= 0 || width > 8192 || height > 8192 || stride < (long)width * 4 ||
                    required <= 0 || required > ZaMaxFrameBytes || frame.Pixels.Length < required)
                    throw new InvalidOperationException("Z Audio supplied an invalid or oversized BGRA frame.");
                if (zaVideoBitmap == null || zaVideoBitmap.PixelWidth != width || zaVideoBitmap.PixelHeight != height)
                    zaVideoBitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr32, null);
                var rect = new Int32Rect(0, 0, width, height);
                // Use the SDK's managed buffer directly where possible; one reusable WPF surface.
                if (MemoryMarshal.TryGetArray(frame.Pixels, out ArraySegment<byte> bytes) && bytes.Array != null)
                    zaVideoBitmap.WritePixels(rect, bytes.Array, stride, bytes.Offset);
                else zaVideoBitmap.WritePixels(rect, frame.Pixels.ToArray(), stride, 0);
                zaLastFrame = frame;
                if (!ReferenceEquals(VideoSurface.Source, zaVideoBitmap))
                {
                    VideoSurface.Source = zaVideoBitmap;
                    UpdateVideoWindow();
                }
            }
            var subtitles = presentation.Subtitles;
            // These are the engine's active cues, already adjusted by its subtitle delay.
            var caption = subtitles != null && subtitles.Generation == generation
                ? string.Join("\n", subtitles.Cues.Take(8).Select(c => c.Text)).Trim() : "";
            if (caption.Length > 4096) caption = caption[..4096];
            if (caption != zaCaption) { zaCaption = caption; videoWindow?.SetZaCaption(caption); }
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(p, zaPlayer) && !closing) Failed(new InvalidOperationException("Z Audio video presentation failed. Select LibVLC or Windows in Audio settings to retry.", ex));
        }
    }

    private async Task<string?> RunZaSubtitleAsync(Za.MediaPlayer p, long token, Func<CancellationToken,Task<bool>> operation)
    {
        if (!CurrentZa(p, token) || !opened || !zaVideoRequested) return null;
        if (zaSubtitleRequest != null) return "A subtitle request is already in progress.";
        using var request = new CancellationTokenSource();
        zaSubtitleRequest = request;
        try
        {
            bool applied = await operation(request.Token);
            if (!CurrentZa(p, token) || request.IsCancellationRequested) return null;
            RenderZaVideo();
            return CurrentZa(p, token) ? applied ? "Subtitle setting applied." : "Subtitle request not applied." : null;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return null; }
        catch (Exception ex) { return CurrentZa(p, token) ? "Subtitle option failed: " + ex.Message : null; }
        finally { if (ReferenceEquals(zaSubtitleRequest, request)) zaSubtitleRequest = null; }
    }
}
