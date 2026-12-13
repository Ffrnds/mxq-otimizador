# Gera o zip da versao para publicar na pagina de Releases do GitHub:
#   compila, roda o autoteste e cria out\MXQ-Otimizador-vX.Y.Z.zip
# Uso:  powershell -ExecutionPolicy Bypass -File scripts\empacotar.ps1
$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$m = Select-String -Path (Join-Path $raiz 'src\Versao.cs') -Pattern 'Texto = "([^"]+)"'
if (-not $m) { throw "Versao nao encontrada em src\Versao.cs" }
$versao = $m.Matches[0].Groups[1].Value

$pasta = Join-Path $raiz 'out\MXQ-Otimizador'
if (Test-Path $pasta) { Remove-Item $pasta -Recurse -Force }
& (Join-Path $raiz 'scripts\build.ps1')
& (Join-Path $raiz 'scripts\testar.ps1') | Select-String 'FALHA|RESULTADO'
if ($LASTEXITCODE -ne 0) { throw "Autoteste falhou; nada foi empacotado." }

$zip = Join-Path $raiz "out\MXQ-Otimizador-v$versao.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($pasta, $zip, 'Optimal', $true)
$sha = (Get-FileHash $zip -Algorithm SHA256).Hash
Set-Content -Path "$zip.sha256" -Value "$sha  $(Split-Path -Leaf $zip)" -Encoding ASCII
Write-Output "OK: $zip"
Write-Output "SHA256: $sha"
exit 0
