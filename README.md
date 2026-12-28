# Slate
On 64-bit Windows, open PowerShell in the cloned folder and run `.\build.ps1` once. The script downloads and verifies FFmpeg if missing and builds Slate.exe and SlateTrim.exe. Keep all three executables together. Conversions work offline.

1. Drop MP4 files onto Slate or click Add MP4s. Duplicate paths are skipped.
2. Select shared quality, speed, encoder and output format. Auto tries NVIDIA NVENC first and retries on CPU with x265 if FFmpeg fails. Quality settings use CQ on NVIDIA and CRF on CPU. Equal numbers do not guarantee equal quality.
3. Choose 1 to 4 concurrent files. Start with one. Higher concurrency uses more resources and may not increase overall speed.
4. Click Convert queue. The percentage averages per-file progress equally. Failed and cancelled files retain their last reported progress.

Raw .hevc is video only. Select .mp4 to keep all audio tracks. Both formats encode the first non-cover video and omit subtitles. Output size can exceed the original.

Outputs go beside the originals unless you choose Output folder. Double-click a queued row to rename the output. Changing format or folder resets unfinished output names. Slate adds numeric suffixes for collisions and never overwrites existing files.

Pause queue lets active files finish before starting more. Resume queue continues. Cancel all stops this batch and discards partial files. Retry failed / cancelled processes only those files. Double-click a failed row for details. The queue is held in memory until you close Slate.

To rebuild both apps, run build.ps1 with Windows PowerShell. It uses the .NET Framework compiler and downloads a checksum-verified Windows FFmpeg executable from imageio-ffmpeg if missing. Review FFmpeg and x265 licensing before redistributing binaries.
## Slate Trim
Run SlateTrim.exe beside ffmpeg.exe. Open or drop a video, move the timeline to preview a still frame, and use Set start and Set end or enter seconds directly. Save clip creates a new H.264 MP4 with AAC audio when available. It re-encodes using the CPU. Raw HEVC has no audio and may require scanning the whole file to determine its duration. Timing depends on available frame rate metadata.
