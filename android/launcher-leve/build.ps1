# Compila o Launcher Leve sem Gradle: aapt2 -> javac -> d8 -> zipalign -> apksigner.
#
# Precisa de: Android SDK (build-tools + uma plataforma >= 24) e JDK 17.
#   SDK: variavel ANDROID_HOME (ou ANDROID_SDK_ROOT), ou a pasta padrao do Android Studio.
#   JDK: variavel JAVA_HOME, ou java no PATH.
#
# Assinatura (importante):
#   LAUNCHER_KEYSTORE        caminho do .jks   (padrao: keystore.jks nesta pasta - NAO vai para o git)
#   LAUNCHER_KEYSTORE_PASS   senha do keystore (obrigatoria)
#   Se o keystore nao existir, um novo e criado com essa senha.
#   Use SEMPRE o mesmo keystore: caixas que ja tem o Launcher Leve so aceitam
#   atualizacao assinada pela mesma chave.
#
# Uso:  powershell -ExecutionPolicy Bypass -File build.ps1 [-Saida pasta]
param([string]$Saida = '')
$ErrorActionPreference = 'Stop'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Saida) { $Saida = Join-Path $aqui 'out' }
New-Item -ItemType Directory -Force $Saida | Out-Null

# ---- SDK ----
$sdk = @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, "$env:LOCALAPPDATA\Android\Sdk", "$env:USERPROFILE\Android\Sdk") |
       Where-Object { $_ -and (Test-Path (Join-Path $_ 'build-tools')) } | Select-Object -First 1
if (-not $sdk) { throw "Android SDK nao encontrado. Defina ANDROID_HOME." }
$bt = Get-ChildItem (Join-Path $sdk 'build-tools') -Directory |
      Where-Object { Test-Path (Join-Path $_.FullName 'aapt2.exe') } |
      Sort-Object { [version]($_.Name -replace '[^0-9.].*$', '') } | Select-Object -Last 1
if (-not $bt) { throw "build-tools nao encontrado em $sdk" }
$bt = $bt.FullName
# compila contra a menor plataforma >= 24 instalada (o app usa so APIs do Android 7)
$plat = Get-ChildItem (Join-Path $sdk 'platforms') -Directory -Filter 'android-*' |
        Where-Object { ($_.Name -replace 'android-', '') -match '^\d+$' -and [int]($_.Name -replace 'android-', '') -ge 24 } |
        Sort-Object { [int]($_.Name -replace 'android-', '') } | Select-Object -First 1
if (-not $plat) { throw "Nenhuma plataforma android-24 ou maior instalada no SDK." }
$jar = Join-Path $plat.FullName 'android.jar'

# ---- JDK ----
$jbin = $null
if ($env:JAVA_HOME -and (Test-Path (Join-Path $env:JAVA_HOME 'bin\javac.exe'))) { $jbin = Join-Path $env:JAVA_HOME 'bin' }
if (-not $jbin) { $c = Get-Command javac -ErrorAction SilentlyContinue; if ($c) { $jbin = Split-Path -Parent $c.Source } }
if (-not $jbin) {
    # pastas de instalacao comuns (Microsoft, Adoptium/Temurin, Oracle, JDK do Android Studio)
    $cand = @("$env:ProgramFiles\Microsoft\jdk-*", "$env:ProgramFiles\Eclipse Adoptium\jdk-*", "$env:ProgramFiles\Java\jdk*",
              "$env:ProgramFiles\Android\Android Studio\jbr")
    $jbin = $cand | ForEach-Object { Get-Item $_ -ErrorAction SilentlyContinue } |
            Where-Object { Test-Path (Join-Path $_.FullName 'bin\javac.exe') } |
            Sort-Object Name | Select-Object -Last 1 | ForEach-Object { Join-Path $_.FullName 'bin' }
}
if (-not $jbin) { throw "JDK nao encontrado. Instale o JDK 17 (ex.: winget install Microsoft.OpenJDK.17) ou defina JAVA_HOME." }
$env:JAVA_HOME = Split-Path -Parent $jbin
$env:PATH = "$jbin;$env:PATH"

# ---- chave de assinatura ----
$ks = if ($env:LAUNCHER_KEYSTORE) { $env:LAUNCHER_KEYSTORE } else { Join-Path $aqui 'keystore.jks' }
$senha = $env:LAUNCHER_KEYSTORE_PASS
if (-not $senha) { throw "Defina a variavel LAUNCHER_KEYSTORE_PASS com a senha do keystore (veja o comentario no topo deste arquivo)." }

Write-Output "SDK: $sdk | build-tools: $(Split-Path -Leaf $bt) | plataforma: $($plat.Name)"

# pasta temporaria curta (evita o limite de 260 caracteres de caminho do Windows)
$b = Join-Path ([IO.Path]::GetTempPath()) ("launcherleve-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Force "$b\classes", "$b\dex" | Out-Null

function Rodar([string]$exe, [string[]]$argumentos) {
    & $exe @argumentos
    if ($LASTEXITCODE -ne 0) { throw "falhou: $(Split-Path -Leaf $exe) (codigo $LASTEXITCODE)" }
}

Rodar "$bt\aapt2.exe" @('link', '-o', "$b\base.apk", '-I', $jar, '--manifest', "$aqui\AndroidManifest.xml",
                       '--min-sdk-version', '21', '--target-sdk-version', '24')
$fontes = Get-ChildItem "$aqui\src" -Recurse -Filter *.java | ForEach-Object { $_.FullName }
Rodar "$jbin\javac.exe" (@('-source', '8', '-target', '8', '-bootclasspath', $jar, '-encoding', 'UTF-8',
                         '-Xlint:-options', '-d', "$b\classes") + $fontes)
$classes = Get-ChildItem "$b\classes" -Recurse -Filter *.class | ForEach-Object { $_.FullName }
Rodar "$bt\d8.bat" (@('--release', '--min-api', '21', '--lib', $jar, '--output', "$b\dex") + $classes)
Push-Location "$b\dex"
try { Rodar "$bt\aapt.exe" @('add', "$b\base.apk", 'classes.dex') } finally { Pop-Location }
Rodar "$bt\zipalign.exe" @('-f', '-p', '4', "$b\base.apk", "$b\aligned.apk")

if (-not (Test-Path $ks)) {
    Write-Output "Criando keystore novo em $ks (guarde-o: atualizacoes precisam da mesma chave)."
    Rodar "$jbin\keytool.exe" @('-genkeypair', '-keystore', $ks, '-alias', 'leve', '-keyalg', 'RSA', '-keysize', '2048',
                               '-validity', '10000', '-storepass', $senha, '-keypass', $senha, '-dname', 'CN=Launcher Leve')
}
$env:MXQ_KS_PASS = $senha    # passada por variavel para nao aparecer na linha de comando
$apk = Join-Path $Saida 'LauncherLeve.apk'
Rodar "$bt\apksigner.bat" @('sign', '--ks', $ks, '--ks-pass', 'env:MXQ_KS_PASS', '--out', $apk, "$b\aligned.apk")
Remove-Item Env:\MXQ_KS_PASS
Remove-Item "$apk.idsig" -ErrorAction SilentlyContinue
Rodar "$bt\apksigner.bat" @('verify', $apk)
Remove-Item $b -Recurse -Force -ErrorAction SilentlyContinue
Write-Output "OK: $apk ($((Get-Item $apk).Length) bytes)"
