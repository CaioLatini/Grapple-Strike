# Copies the browser build (Builds\WebGL) to Builds\WebPublish, ready to upload to GitHub Pages:
# without the Burst debug folder ("DoNotShip") and with .nojekyll (GitHub serves the files as they are).
#   powershell -ExecutionPolicy Bypass -File Tools\prepare-publish.ps1
$src = Join-Path $PSScriptRoot '..\Builds\WebGL'
$dst = Join-Path $PSScriptRoot '..\Builds\WebPublish'
if (-not (Test-Path (Join-Path $src 'index.html'))) { Write-Host "Gere a versao de navegador primeiro (Builds\WebGL)." -ForegroundColor Red; exit 1 }
if (Test-Path $dst) { Remove-Item $dst -Recurse -Force }
New-Item -ItemType Directory -Force $dst | Out-Null
Get-ChildItem $src -Force | Where-Object { $_.Name -notlike '*DoNotShip*' } | Copy-Item -Destination $dst -Recurse -Force
New-Item -ItemType File (Join-Path $dst '.nojekyll') -Force | Out-Null
$files = Get-ChildItem $dst -Recurse -File -Force
$big = $files | Where-Object { $_.Length -gt 25MB }
Write-Host ("Pronto: {0} arquivos, {1:N1} MB em {2}" -f $files.Count, (($files | Measure-Object Length -Sum).Sum / 1MB), (Resolve-Path $dst))
if ($big) { Write-Host "Arquivos acima de 25 MB (o envio pelo site do GitHub nao aceita; use Git): $($big.Name -join ', ')" -ForegroundColor Yellow }
