# Slate and Slate Trim

Two Windows desktop apps for processing videos locally with FFmpeg. Both save new files and leave the originals untouched.

| App | Use it to | Output |
| --- | --- | --- |
| Slate | Convert a batch of MP4 files to H.265 (HEVC) | Raw `.hevc` video or `.mp4` with audio |
| Slate Trim | Preview frames and extract a clip from one video | H.264 `.mp4` with AAC audio when available |

## Build and run

Git ignores `*.exe`, so a fresh clone contains only the source and build files. On 64-bit Windows with Windows PowerShell and the .NET Framework compiler installed, open PowerShell in the repository folder and run:

```powershell
.\build.ps1
```

If `ffmpeg.exe` is missing, the script downloads the Windows x64 package for [imageio-ffmpeg 0.8.2](https://pypi.org/project/imageio-ffmpeg/0.8.2/) from PyPI, checks the package's SHA-256 hash, extracts only `ffmpeg.exe`, and deletes the temporary archive. An existing `ffmpeg.exe` is reused without verification. Python is not required.

The script compiles both apps using the .NET Framework C# compiler. Double-click **Slate.exe** or **SlateTrim.exe** to launch it. Keep `ffmpeg.exe` in the same folder as each app you use. Both apps work offline after setup.

To rebuild after source changes, close both apps and run the script again. Review FFmpeg and x265 licensing before redistributing binaries.

## Convert videos with Slate

1. Drop MP4 files onto Slate or click **+ Add MP4s**. Slate skips duplicate paths.
2. Choose **Output**. The default **.hevc** saves video only. **Choose .mp4 to keep audio.** Both options encode the first video track excluding cover art and omit subtitles. MP4 copies all audio tracks.
3. Choose quality, speed and encoder for the batch. **Auto (prefer NVIDIA)** tries NVENC first and retries with CPU x265 if FFmpeg reports an encoding failure. Select **NVIDIA NVENC** or **CPU (x265)** to use only that encoder.
4. Choose **Concurrent files** from 1 to 4. Start with one. Higher concurrency uses more resources and may not improve throughput.
5. Optionally select **Output folder**, then click **Convert queue**.

By default, Slate saves files beside their originals and adds numeric suffixes to avoid overwriting existing files. Double-click a queued row to rename its output. Changing the format or folder resets unfinished output names.

Quality presets use CQ on NVIDIA and CRF on CPU. The same preset can produce different quality and file sizes across encoders. Output files can be larger than their originals.

### Manage the queue

- **Pause queue** lets active files finish and holds the remaining files until you click **Resume queue**.
- **Cancel all** stops the current batch and removes partial outputs. Completed files stay on disk.
- **Retry failed / cancelled** retries only those files. Double-click a failed row for error details.

Overall progress gives each file equal weight. Failed and cancelled files retain their last reported progress. Closing Slate clears the queue.

## Trim a video with Slate Trim

1. Open or drop a video. The file picker lists MP4, MOV, MKV, WebM, AVI, HEVC, 265 and M4V files.
2. Drag the timeline to preview a still frame. Click **Set start (s)** and **Set end (s)** at the desired points, or enter both times in seconds.
3. Click **Save clip** and choose an unused MP4 filename.

Slate Trim re-encodes clips on the CPU. Raw HEVC files contain no audio and may require a full scan to determine their duration. Timing depends on available frame rate metadata.
