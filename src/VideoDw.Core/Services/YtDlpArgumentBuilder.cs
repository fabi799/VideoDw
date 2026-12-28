using VideoDw.Core.Models;

namespace VideoDw.Core.Services;

public static class YtDlpArgumentBuilder
{
    public const string ProgressPrefix = "VIDEODW_PROG|";
    public const string TitlePrefix = "VIDEODW_TITLE|";
    public const string FilePrefix = "VIDEODW_FILE|";

    public static IReadOnlyList<string> BuildArguments(DownloadRequest request, string ffmpegDirectory)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Url))
        {
            throw new ArgumentException("La URL no puede estar vacía.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.OutputDirectory))
        {
            throw new ArgumentException("La carpeta de destino no puede estar vacía.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(ffmpegDirectory))
        {
            throw new ArgumentException("La ruta de ffmpeg no puede estar vacía.", nameof(ffmpegDirectory));
        }

        var denoPath = Path.Combine(ffmpegDirectory, "deno.exe");

        var args = new List<string>
        {
            "--no-playlist",
            "--encoding", "utf-8",
            "--ffmpeg-location", ffmpegDirectory,
            "--no-js-runtimes",
            "--js-runtimes", $"deno:{denoPath}",
            "--newline",
            "--progress",
            "--progress-template", $"download:{ProgressPrefix}%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s",
            "--no-simulate",
            "--print", $"before_dl:{TitlePrefix}%(title)s",
            "--print", $"after_move:{FilePrefix}%(filepath)s"
        };

        if (request.Format == DownloadFormat.Mp3)
        {
            args.AddRange([
                "-x",
                "--audio-format", "mp3",
                "--audio-quality", "0",
                "--embed-thumbnail",
                "--add-metadata"
            ]);
        }
        else
        {
            args.AddRange([
                "-f", "bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/b",
                "--merge-output-format", "mp4"
            ]);
        }

        string outputTemplate;
        if (request.TimeRange is { IsEmpty: false } range)
        {
            args.Add("--download-sections");
            args.Add(range.ToYtDlpSection());
            args.Add("--force-keyframes-at-cuts");

            outputTemplate = Path.Combine(
                request.OutputDirectory,
                $"%(title)s [{range.ToFilenameSuffix()}].%(ext)s");
        }
        else
        {
            outputTemplate = Path.Combine(
                request.OutputDirectory,
                "%(title)s.%(ext)s");
        }

        args.Add("-o");
        args.Add(outputTemplate);
        args.Add(request.Url);

        return args;
    }
}
