# Roda o autoteste do programa compilado (sem caixa: so regras, travas e leitura de respostas).
# Com -Ip, tambem le uma caixa real SEM alterar nada.
# Uso:  powershell -ExecutionPolicy Bypass -File scripts\testar.ps1 [-Ip 192.168.0.50]
param([string]$Ip = '', [string]$Pasta = '')
$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
if (-not $Pasta) { $Pasta = Join-Path $raiz 'out\MXQ-Otimizador' }
$exe = Join-Path $Pasta 'MXQ-Otimizador.exe'
if (-not (Test-Path $exe)) { throw "Compile antes: scripts\build.ps1" }
$a = @('--autoteste'); if ($Ip) { $a += $Ip }
$p = Start-Process $exe -ArgumentList $a -PassThru -Wait
$rel = Join-Path $Pasta 'autoteste.txt'
Get-Content $rel -Encoding UTF8
Remove-Item $rel -ErrorAction SilentlyContinue
if ($p.ExitCode -ne 0) { Write-Output "FALHAS: $($p.ExitCode)"; exit $p.ExitCode }
