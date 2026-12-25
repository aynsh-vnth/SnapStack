param(
    [Parameter(Mandatory)] [string] $FrameDirectory,
    [Parameter(Mandatory)] [string] $Destination
)
$ErrorActionPreference = 'Stop'
$manifest = Join-Path $FrameDirectory 'frames.ffconcat'
if (!(Test-Path -LiteralPath $manifest)) { throw 'Run the opt-in demo test first.' }
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
$video = Join-Path $Destination 'SnapStack-demo.mp4'
$gif = Join-Path $Destination 'SnapStack-demo.gif'
$palette = Join-Path $FrameDirectory 'palette.png'
$timings = Get-Content -LiteralPath $manifest | Where-Object { $_ -like 'duration *' } |
    ForEach-Object { [double]::Parse($_.Split(' ')[1], [Globalization.CultureInfo]::InvariantCulture) }
$duration = ($timings | Measure-Object -Sum).Sum.ToString('F4', [Globalization.CultureInfo]::InvariantCulture)
# Keep memory bounded. The palette and GIF are calculated in separate passes.
& ffmpeg -hide_banner -loglevel error -y -threads 2 -f concat -safe 1 -i $manifest -t $duration -vf 'fps=24,format=yuv420p' -an -c:v libx264 -threads 2 -crf 16 -preset fast -movflags +faststart -map_metadata -1 $video
if ($LASTEXITCODE) { throw 'Video encoding failed.' }
$scale = 'fps=12,scale=900:-2:flags=lanczos'
& ffmpeg -hide_banner -loglevel error -y -threads 2 -f concat -safe 1 -i $manifest -vf "$scale,palettegen=max_colors=224:stats_mode=full" -frames:v 1 $palette
if ($LASTEXITCODE) { throw 'Palette generation failed.' }
& ffmpeg -hide_banner -loglevel error -y -threads 2 -f concat -safe 1 -i $manifest -i $palette -t $duration -filter_complex "[0:v]$scale[v];[v][1:v]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle" -loop 0 $gif
if ($LASTEXITCODE) { throw 'GIF encoding failed.' }
Get-Item -LiteralPath $video,$gif | Select-Object Name,Length
