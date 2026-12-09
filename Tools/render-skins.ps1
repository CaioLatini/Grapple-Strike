# Renders the skin pictures: every ArtSource\Skins\*.svg (static drawing) or *.html (drawing built by a script, with
# <meta name="size" content="W,H">) becomes Assets\Resources\Skins\<name>.png at its own size, using Microsoft Edge
# (or Chrome) in headless mode. Run it after editing a drawing, then reopen Unity.
#   powershell -ExecutionPolicy Bypass -File Tools\render-skins.ps1 [name ...]
param([string[]]$Names)
$root = Split-Path $PSScriptRoot -Parent
$src = Join-Path $root 'ArtSource\Skins'
$dst = Join-Path $root 'Assets\Resources\Skins'
New-Item -ItemType Directory -Force $dst | Out-Null
$browser = @('C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe', 'C:\Program Files\Google\Chrome\Application\chrome.exe') | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $browser) { Write-Host 'Edge/Chrome nao encontrado.' -ForegroundColor Red; exit 1 }
$profileDir = Join-Path $env:TEMP 'gs-skin-render'
$files = Get-ChildItem $src | Where-Object { ($_.Extension -eq '.svg' -or $_.Extension -eq '.html') -and (-not $Names -or $Names -contains $_.BaseName) }
New-Item -ItemType Directory -Force $profileDir | Out-Null
foreach ($f in $files) {
    $text = Get-Content $f.FullName -Raw
    if ($f.Extension -eq '.html') {
        if ($text -notmatch 'name="size"\s+content="(\d+),(\d+)"') { Write-Host "$($f.Name): sem <meta name=size>" -ForegroundColor Yellow; continue }
        $w = [int]$Matches[1]; $h = [int]$Matches[2]
        $html = $f.FullName
    } else {
        if ($text -notmatch 'width="(\d+)"\s+height="(\d+)"') { Write-Host "$($f.Name): sem width/height" -ForegroundColor Yellow; continue }
        $w = [int]$Matches[1]; $h = [int]$Matches[2]
        # a tiny page that shows the drawing at 1:1 with no margin
        $html = Join-Path $profileDir ($f.BaseName + '.html')
        $uri = ([Uri]$f.FullName).AbsoluteUri
        Set-Content -Path $html -Encoding utf8 -Value "<html><body style='margin:0;overflow:hidden;background:#000'><img src='$uri' width='$w' height='$h' style='display:block'></body></html>"
    }
    $out = Join-Path $dst ($f.BaseName + '.png')
    if (Test-Path $out) { Remove-Item $out -Force }
    $args = @('--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1', "--user-data-dir=$profileDir\profile",
              "--window-size=$w,$h", '--virtual-time-budget=3000', "--screenshot=$out", ([Uri]$html).AbsoluteUri)
    $p = Start-Process $browser -ArgumentList $args -PassThru -WindowStyle Hidden
    if (-not $p.WaitForExit(60000)) { $p.Kill(); Write-Host "$($f.Name): tempo esgotado" -ForegroundColor Red; continue }
    if (Test-Path $out) { Write-Host ("{0}: {1}x{2} -> {3:N0} KB" -f $f.BaseName, $w, $h, ((Get-Item $out).Length / 1KB)) }
    else { Write-Host "$($f.Name): falhou" -ForegroundColor Red }
}
