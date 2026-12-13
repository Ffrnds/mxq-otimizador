# Como funciona

## Conexão

O programa usa o `adb.exe` (Android Platform Tools) que vai junto dele e conecta em `IP:5555`.

O adb pela rede fica desligado na maioria das caixas e precisa ser aberto pelo Terminal da própria caixa (`setprop service.adb.tcp.port 5555`, `stop adbd`, `start adbd`). Isso se desfaz quando a caixa reinicia, o que é bom: o acesso não fica aberto para sempre.

O root funciona de duas formas, e o programa detecta sozinho qual é a da caixa:

- **adb já entra como root**: a caixa roda o `adbd` como root depois do `su` no Terminal. É o caso da MXQ com Android 7.
- **adb entra como usuário `shell`, mas existe `su`**: cada comando passa por `su -c '...'`. É o caso de caixas com Android 10.

## Verificar aparelho

1. `pm list packages -3 -i` lista os apps instalados pelo usuário e quem instalou cada um.
2. Malware disfarçado de app de sistema também entra na lista, conferido contra `regras.txt`.
3. `cmd package query-activities` encontra as telas iniciais (launchers). A tela inicial atual só pode ser removida junto com a instalação do Launcher Leve, para a caixa nunca ficar sem tela inicial.
4. Cada app é classificado por `Regras.Analisar`:
   - está em `[malware]` → **Malware**;
   - está em `[suspeitos]`, foi instalado por um malware, usa nome `com.android.*` mas foi instalado por fora, tem nome malformado (`om.`) ou tem palavras como "optimizer" ou "rewards" → **Suspeito**;
   - o resto → **App comum**, com a descrição de `[apps]` quando houver.

Também são lidos `getprop`, `/proc/meminfo`, `df` e a temperatura. O programa compara a versão do Android que a caixa anuncia com o SDK real, e a RAM anunciada com um limite plausível, para mostrar quando a caixa mente.

## Executar limpeza

Ordem dos passos:

1. **Backup**: `pm path` e `adb pull` do APK, e `tar` de `/data/data/<pacote>`, para `backups\mxq_DATA\`. Se faltar algum arquivo, o programa pergunta antes de continuar.
2. **Animações em 0,5x**: `settings put global ...`.
3. **Remoção**:
   - os instaladores escondidos saem primeiro;
   - app de usuário: `pm uninstall`; se não sair, `pm disable`;
   - app de sistema: `pm disable`, que é reversível com `pm enable`.
4. **Volta sozinho?** O programa espera 20 s e confere se algum app removido reapareceu. Se sim, remove de novo e avisa que pode haver outro instalador.
5. **Launcher Leve**: `adb install`, depois `cmd package set-home-activity`. O launcher antigo só é desativado depois que o novo assumiu.
6. **Limpeza automática**: copia `limpeza.sh` para `/data/local/limpeza/` e coloca uma linha no script de boot da caixa. Só funciona em caixas com busybox e esse script de boot; nas outras, o programa avisa e pula.

Antes de cada remoção o programa confere se a caixa ainda responde. Se a conexão cair, ele para na hora.

## Travas de segurança

- `NUNCA_MEXER` (em `Regras.cs`): `android`, `systemui`, `settings`, `phone`, os `providers`, `packageinstaller`, `shell`, teclado, Google/Play Store, SuperSU e o Launcher Leve. O `regras.txt` não consegue colocar nenhum deles como malware, suspeito ou "sistema inútil".
- Nomes de pacote são validados (só letras, números, `.` e `_`) antes de entrar em qualquer comando. Isso impede injetar comandos pelo nome.
- O autoteste (`--autoteste`) cobre essas travas, o leitor de regras e a leitura das respostas reais da caixa.

## Controle da TV

A TV pode mandar comandos para a caixa de dois jeitos:

- **Infravermelho**: a caixa "escuta" o controle da TV porque tem um mapa `customer_ir_XXXX.kl` para o endereço daquele controle. O programa grava os códigos com `getevent` enquanto você aperta o volume, lê o endereço (ex.: `fb04` no controle LG) e renomeia só aquele mapa para `.bak`, o que é reversível. Depois pede para testar os dois controles e desfaz se o da caixa tiver parado.
- **HDMI-CEC**: o programa mostra o nome dessa função em cada marca de TV (`[marcas_tv]` em `regras.txt`) e permite desligar o CEC na caixa.

## Imagem cortada (overscan)

`wm overscan esq,cima,dir,baixo` em pixels, calculado a partir da porcentagem e do `wm size`. Funciona do Android 4.3 ao 10.

## Launcher Leve

Uma única `Activity` em Java puro, sem bibliotecas:
- grade de apps, com o UniTV fixado em primeiro;
- relógio;
- segurar o botão OK abre as informações do app.

O APK tem cerca de 16 KB e não tem serviços em segundo plano. Ele é compilado sem Gradle (`aapt2` → `javac` → `d8` → `zipalign` → `apksigner`).
