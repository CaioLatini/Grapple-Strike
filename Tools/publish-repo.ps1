# Copies the project into the GitHub repository clone and commits it:
#   - the source (Assets, Packages, ProjectSettings, ArtSource, Tools) and this README as DEVELOPMENT.md;
#   - the browser build (Builds\WebGL) into docs/jogar, which GitHub Pages serves.
# The website itself (docs/index.html, docs/site, docs/jogar/index.html) and the repo README live only in the repo.
#   powershell -ExecutionPolicy Bypass -File Tools\publish-repo.ps1 [-Message "texto do commit"] [-NoBuild]
# Then open GitHub Desktop and click "Push origin".
param(
    [string]$Repo = (Join-Path $env:USERPROFILE 'GitHub\grapple-strike'),
    [string]$Message = 'Atualiza o jogo',
    [switch]$NoBuild
)
$proj = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (-not (Test-Path (Join-Path $Repo '.git'))) { Write-Host "Nao achei o repositorio em $Repo." -ForegroundColor Red; exit 1 }
$git = Get-ChildItem (Join-Path $env:LOCALAPPDATA 'GitHubDesktop\app-*\resources\app\git\cmd\git.exe') -ErrorAction SilentlyContinue | Sort-Object FullName | Select-Object -Last 1 -ExpandProperty FullName
if (-not $git) { $git = (Get-Command git -ErrorAction SilentlyContinue).Source }
if (-not $git) { Write-Host "Git nao encontrado (instale o GitHub Desktop)." -ForegroundColor Red; exit 1 }

# bring in edits made on github.com first (README, site text)
Push-Location $Repo
& $git pull -q --ff-only
if ($LASTEXITCODE -ne 0) { Pop-Location; Write-Host "Nao consegui atualizar o clone (git pull). Resolva no GitHub Desktop e rode de novo." -ForegroundColor Red; exit 1 }
Pop-Location

# source
foreach ($dir in 'Assets', 'Packages', 'ProjectSettings', 'ArtSource', 'Tools') {
    robocopy (Join-Path $proj $dir) (Join-Path $Repo $dir) /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { Write-Host "Falha copiando $dir" -ForegroundColor Red; exit 1 }
}
Copy-Item (Join-Path $proj 'README.md') (Join-Path $Repo 'DEVELOPMENT.md') -Force

# browser build
if (-not $NoBuild) {
    $web = Join-Path $proj 'Builds\WebGL'
    if (-not (Test-Path (Join-Path $web 'Build\WebGL.loader.js'))) { Write-Host "Sem build de navegador em Builds\WebGL (use -NoBuild para subir so o codigo)." -ForegroundColor Red; exit 1 }
    foreach ($dir in 'Build', 'StreamingAssets') {
        $from = Join-Path $web $dir; if (-not (Test-Path $from)) { continue }
        robocopy $from (Join-Path $Repo "docs\jogar\$dir") /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    }
}

Push-Location $Repo
& $git add -A
& $git -c user.name="Caio Latini" -c user.email="CaioLatini@users.noreply.github.com" commit -q -m $Message
if ($LASTEXITCODE -eq 0) { Write-Host "Commit feito. Abra o GitHub Desktop e clique em Push origin." -ForegroundColor Green } else { Write-Host "Nada mudou." -ForegroundColor Yellow }
Pop-Location
