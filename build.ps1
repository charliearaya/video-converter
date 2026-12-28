$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (!(Test-Path .\ffmpeg.exe)) {
    $package = Join-Path $env:TEMP ([guid]::NewGuid().ToString()+'.zip')
    try {
        $client = New-Object System.Net.WebClient
        $client.DownloadFile('https://files.pythonhosted.org/packages/d9/07/73b19acba7237928a8199c5526d9370b842bf51db457c4cbe835d7d2b9cd/imageio_ffmpeg-0.8.2-py3-none-win_amd64.whl',$package)
        if ((Get-FileHash $package).Hash -ne 'c5d528e1daa9c17c71d7a600c31e1a0983ca739a20dd014159b2b7431b0b1ea7') { throw 'Checksum mismatch' }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::OpenRead($package)
        try {
            $entry = $zip.Entries | Where-Object Name -like 'ffmpeg*.exe'
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, "$PSScriptRoot\ffmpeg.exe")
        } finally { $zip.Dispose() }
    } finally { if (Test-Path $package) { Remove-Item -LiteralPath $package } }
}
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /out:Slate.exe Slate.cs
if ($LASTEXITCODE) { throw 'Compilation failed' }
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /out:SlateTrim.exe TrimVideo.cs
if ($LASTEXITCODE) { throw 'Trimmer compilation failed' }
