# Compila o MXQ Otimizador e monta o pacote completo em out\MXQ-Otimizador.
# Usa o compilador C# que ja vem no Windows (.NET Framework 4) - nao precisa instalar Visual Studio.
#
# Antes, uma vez:  scripts\baixar-dependencias.ps1
# Launcher Leve:   compilado na primeira vez (precisa de Android SDK + JDK; veja android\launcher-leve\build.ps1)
#                  e reaproveitado depois. Use -Launcher para recompilar.
#
# Uso:  powershell -ExecutionPolicy Bypass -File scripts\build.ps1 [-Launcher] [-Saida pasta]
param([switch]$Launcher, [string]$Saida = '')
$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$out  = Join-Path $raiz 'out'
if (-not $Saida) { $Saida = Join-Path $out 'MXQ-Otimizador' }
$deps = Join-Path $raiz 'deps'
$csc  = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }

foreach ($f in 'adb.exe', 'AdbWinApi.dll', 'AdbWinUsbApi.dll', 'TerminalEmulator.apk') {
    if (-not (Test-Path (Join-Path $deps $f))) { throw "Falta deps\$f. Rode antes: scripts\baixar-dependencias.ps1" }
}

# ---- Launcher Leve (APK) ----
$apkLauncher = Join-Path $out 'LauncherLeve.apk'
if ($Launcher -or -not (Test-Path $apkLauncher)) {
    & (Join-Path $raiz 'android\launcher-leve\build.ps1') -Saida $out
    if (-not (Test-Path $apkLauncher)) { throw "O Launcher Leve nao foi gerado." }
}

# ---- monta a pasta do pacote ----
New-Item -ItemType Directory -Force (Join-Path $Saida 'recursos'), (Join-Path $Saida 'licencas') | Out-Null
foreach ($f in 'adb.exe', 'AdbWinApi.dll', 'AdbWinUsbApi.dll') { Copy-Item (Join-Path $deps $f) $Saida -Force }
Copy-Item (Join-Path $deps 'TerminalEmulator.apk') (Join-Path $Saida 'recursos') -Force
Copy-Item $apkLauncher (Join-Path $Saida 'recursos') -Force
Copy-Item (Join-Path $raiz 'regras\regras.txt') $Saida -Force
Copy-Item (Join-Path $raiz 'pacote\LEIA.txt') $Saida -Force
Copy-Item (Join-Path $raiz 'LICENSE') (Join-Path $Saida 'licencas\LICENSE.txt') -Force
Copy-Item (Join-Path $raiz 'pacote\licencas\*') (Join-Path $Saida 'licencas') -Force
Get-ChildItem (Join-Path $deps 'licencas') -File | Copy-Item -Destination (Join-Path $Saida 'licencas') -Force

# o script da caixa precisa de quebras de linha Unix (LF), sem BOM
$sh = Get-Content -Raw -Encoding UTF8 (Join-Path $raiz 'android\limpeza.sh')
[IO.File]::WriteAllText((Join-Path $Saida 'recursos\limpeza.sh'), ($sh -replace "`r`n", "`n"), (New-Object Text.UTF8Encoding($false)))

# ---- compila ----
$fontes = Get-ChildItem (Join-Path $raiz 'src') -Filter *.cs | ForEach-Object { $_.FullName }
& $csc /nologo /codepage:65001 /optimize+ /target:winexe /out:"$Saida\MXQ-Otimizador.exe" `
    "/resource:$(Join-Path $raiz 'regras\regras.txt'),regras.txt" `
    /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll `
    $fontes
if ($LASTEXITCODE -ne 0) { throw "Falha na compilacao ($LASTEXITCODE)" }
Write-Output "OK: $Saida\MXQ-Otimizador.exe"
exit 0
