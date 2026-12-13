# Baixa os programas de terceiros que vao no pacote (NAO ficam no git):
#   - adb (Android Platform Tools, Google)        -> deps\adb.exe, AdbWinApi.dll, AdbWinUsbApi.dll
#   - Terminal Emulator (Jack Palevich, F-Droid)  -> deps\TerminalEmulator.apk  (checksum conferido)
#   - textos de licenca                            -> deps\licencas\
# Uso:  powershell -ExecutionPolicy Bypass -File scripts\baixar-dependencias.ps1 [-Forcar]
param([switch]$Forcar)
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$ProgressPreference = 'SilentlyContinue'
$raiz = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$deps = Join-Path $raiz 'deps'
New-Item -ItemType Directory -Force (Join-Path $deps 'licencas') | Out-Null
$tmp = Join-Path $deps 'tmp'
New-Item -ItemType Directory -Force $tmp | Out-Null

# Versao fixa do Terminal Emulator publicada pelo F-Droid (assinada pelo F-Droid).
$TERMINAL_URL    = 'https://f-droid.org/repo/jackpal.androidterm_72.apk'
$TERMINAL_SHA256 = '95095176CA3FA421102352ECAEA0FFFB6D13527DB023967A7CFA280F7BC05CB5'
$ADB_URL         = 'https://dl.google.com/android/repository/platform-tools-latest-windows.zip'
$APACHE_URL      = 'https://www.apache.org/licenses/LICENSE-2.0.txt'

function Baixar([string]$url, [string]$destino) {
    Write-Output "Baixando $url"
    Invoke-WebRequest -Uri $url -OutFile $destino -UseBasicParsing
}

# ---- adb ----
if ($Forcar -or -not (Test-Path (Join-Path $deps 'adb.exe'))) {
    $zip = Join-Path $tmp 'platform-tools.zip'
    Baixar $ADB_URL $zip
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $z = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        foreach ($nome in 'adb.exe', 'AdbWinApi.dll', 'AdbWinUsbApi.dll', 'NOTICE.txt') {
            $e = $z.Entries | Where-Object { $_.FullName -eq "platform-tools/$nome" } | Select-Object -First 1
            if (-not $e) { throw "platform-tools/$nome nao encontrado no zip" }
            $para = if ($nome -eq 'NOTICE.txt') { Join-Path $deps 'licencas\adb-NOTICE.txt' } else { Join-Path $deps $nome }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $para, $true)
        }
    } finally { $z.Dispose() }
    Write-Output ("adb: " + ((& (Join-Path $deps 'adb.exe') version | Select-Object -First 2) -join ' / '))
}

# ---- Terminal Emulator ----
$apk = Join-Path $deps 'TerminalEmulator.apk'
if ($Forcar -or -not (Test-Path $apk)) {
    Baixar $TERMINAL_URL $apk
}
$hash = (Get-FileHash $apk -Algorithm SHA256).Hash
if ($hash -ne $TERMINAL_SHA256) {
    Remove-Item $apk -Force
    throw "TerminalEmulator.apk com checksum diferente do esperado ($hash). Arquivo descartado."
}
Write-Output "Terminal Emulator: checksum OK"

# ---- licencas ----
$ap = Join-Path $deps 'licencas\terminal-apache-2.0.txt'
if ($Forcar -or -not (Test-Path $ap)) { Baixar $APACHE_URL $ap }

Remove-Item $tmp -Recurse -Force
Write-Output "OK: dependencias em $deps"

exit 0
