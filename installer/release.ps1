<#
  Gera uma versão nova do Sensora (instalador + pacote de atualização).

  Uso:
    .\release.ps1 -Version 1.0.1            # só gera, na pasta installer\releases
    .\release.ps1 -Version 1.0.1 -Upload    # gera e publica no GitHub Releases

  O que sai em installer\releases:
    Sensora-win-Setup.exe        instalador para quem ainda não tem o app
    Sensora-<versão>-full.nupkg  pacote completo
    Sensora-<versão>-delta.nupkg só o que mudou desde a versão anterior (é o que os apps já instalados baixam)
    releases.win.json            a lista que o app consulta para saber se há versão nova
#>
param(
    [Parameter(Mandatory)][string]$Version,
    [switch]$Upload
)
$ErrorActionPreference = 'Stop'
$repoUrl  = 'https://github.com/geosegat/sensora'
$root     = Split-Path -Parent $PSScriptRoot
$project  = Join-Path $root 'MonitorSensores\MonitorSensores.csproj'
$publish  = Join-Path $root 'publish\Sensora'
$releases = Join-Path $PSScriptRoot 'releases'
$icon     = Join-Path $root 'MonitorSensores\Assets\Sensora.ico'

# The site takes its version number from the top of site/versoes.js: never publish without the new entry there.
if ($Upload) {
    $entry = [regex]::Match([IO.File]::ReadAllText((Join-Path $root 'site\versoes.js')), '(?s)v: "([^"]+)".*?(?=\bv: "|$)')
    $top = $entry.Groups[1].Value
    if ($top -ne $Version) { throw "site\versoes.js esta na $top. Coloque a $Version no topo da lista antes de publicar." }
    if ($entry.Value -notmatch '\ben: \{') { throw "A $Version esta sem o texto em ingles (en) em site\versoes.js." }
}

# 1. Build a standalone copy of the app with this version number.
if (Test-Path $publish) { Remove-Item -Recurse -Force $publish }
dotnet publish $project -c Release -r win-x64 --self-contained true -p:Version=$Version -o $publish -nologo
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish falhou' }

# 2. When publishing, fetch the previous release first so a small delta package can be made against it.
$token = $null
if ($Upload) {
    $token = if ($env:GITHUB_TOKEN) { $env:GITHUB_TOKEN } else { (gh auth token).Trim() }
    vpk download github --repoUrl $repoUrl --token $token -o $releases
}

# 3. Package: installer, full package, delta package and the release list.
vpk pack --packId Sensora --packVersion $Version --packDir $publish --mainExe Sensora.exe `
    --packTitle Sensora --packAuthors Sensora --icon $icon --outputDir $releases `
    --splashImage (Join-Path $root 'MonitorSensores\Assets\Sensora-256.png')
if ($LASTEXITCODE -ne 0) { throw 'vpk pack falhou' }

# 4. Publish to GitHub Releases.
if ($Upload) {
    vpk upload github --repoUrl $repoUrl --token $token -o $releases `
        --publish --releaseName "Sensora $Version" --tag "v$Version"
    if ($LASTEXITCODE -ne 0) { throw 'vpk upload falhou' }
}

$pattern = [regex]::Escape($Version) + '|Setup|releases'
Get-ChildItem $releases | Where-Object { $_.Name -match $pattern } |
    Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 2) } }
