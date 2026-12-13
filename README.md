# MXQ Otimizador

Programa para Windows que **limpa e acelera TV box Android** (MXQ e parecidas) pela rede, sem precisar resetar a caixa nem perder os apps que você usa.

Muitas dessas caixas vêm de fábrica com **malware escondido**, que instala apps sozinho, vira proxy e mostra anúncios. Também mentem a versão do Android e a quantidade de memória, e ficam lentas e travando. O MXQ Otimizador conecta na caixa pelo ADB e:

- **encontra e remove malware e apps suspeitos**, explicando cada um;
- **deixa você escolher o que fica**, inclusive zerar a caixa;
- faz **backup** (APK + dados) antes de mexer;
- instala uma **tela inicial leve** (Launcher Leve);
- instala uma **limpeza automática** que roda a cada boot;
- corrige o **controle da TV que mexe na caixa** (ex.: o volume avança o vídeo);
- ajusta a **imagem cortada nas bordas** da TV (overscan);
- mostra os **dados reais** da caixa (Android e RAM de verdade, temperatura).

![Janela principal](docs/imagens/principal.png)

> ⚠️ **Use por sua conta e risco, só em aparelhos seus ou com autorização do dono.** O programa usa acesso root para remover e desativar apps. Tudo o que ele faz é reversível (backup + `pm enable`), e as partes vitais do Android são travadas no código. Mesmo assim, não há garantia de nenhum tipo (veja a [licença](LICENSE)).
> "MXQ" descreve apenas o tipo de aparelho; este projeto não tem ligação com nenhum fabricante.

## Download e uso

1. Baixe o `MXQ-Otimizador-vX.Y.Z.zip` em **[Releases](../../releases)** e extraia. Não precisa instalar nada.
2. Na caixa, instale o **Terminal Emulator**: o APK vem no zip, em `recursos\`. Depois rode:
   ```
   su
   setprop service.adb.tcp.port 5555
   stop adbd
   start adbd
   ```
   Isso precisa ser repetido sempre que a caixa reinicia. Se você esquecer, o programa mostra esse passo a passo.
3. Abra o `MXQ-Otimizador.exe` e siga a tela: **Conectar → Verificar aparelho → escolher → Executar limpeza**.
4. No fim, reinicie a caixa. Isso fecha o acesso pela rede.

O passo a passo completo está no [`LEIA.txt`](pacote/LEIA.txt), que vai dentro do zip.

> O Windows SmartScreen ou o antivírus podem avisar ao abrir o `.exe`, porque ele não tem assinatura digital paga. O código está todo aqui, e cada Release traz o checksum SHA-256 do zip.

### Requisitos

- Windows 7 ou mais novo, com .NET Framework 4 (já vem no Windows 8/10/11).
- TV box Android com **root** (`su`), na mesma rede do PC.
- Testado em: MXQ Allwinner H3 com Android 7 (anuncia "13.1"), TV box Allwinner "cupid" com Android 10.

## Como o programa decide o que remover

| Cor | Categoria | Padrão |
|---|---|---|
| 🔴 | **Malware**: lista de pacotes encontrados em caixas infectadas | sai |
| 🟠 | **Suspeito**: nome de sistema instalado por fora, "otimizadores", lojas paralelas, pacotes malformados… | sai |
| 🟡 | **App comum**: IPTV, navegador, espelhamento… | você decide |

As listas ficam em **[`regras/regras.txt`](regras/regras.txt)**, um arquivo de texto que também vai ao lado do `.exe`. Dá para editar sem recompilar. O Android em si, as Configurações, a interface, a Play Store e o SuperSU **nunca** são removidos: essa trava fica no código e o arquivo de regras não consegue mudá-la.

Mais detalhes técnicos em [docs/COMO-FUNCIONA.md](docs/COMO-FUNCIONA.md).

## Achou um malware novo?

Abra uma **issue** com o nome do pacote (aparece na coluna "Pacote"), o que ele fazia e o modelo da caixa. Ou mande um **pull request** adicionando a linha em `regras/regras.txt`. Veja [CONTRIBUINDO.md](CONTRIBUINDO.md).

## Compilar a partir do código

Não precisa de Visual Studio: o compilador C# já vem no Windows.

```powershell
# 1. baixa adb (Google) e Terminal Emulator (F-Droid, com checksum conferido)
powershell -ExecutionPolicy Bypass -File scripts\baixar-dependencias.ps1

# 2. compila tudo em out\MXQ-Otimizador
#    (na primeira vez também compila o Launcher Leve: precisa de Android SDK + JDK 17 e da senha da chave)
$env:LAUNCHER_KEYSTORE_PASS = "sua-senha"
powershell -ExecutionPolicy Bypass -File scripts\build.ps1

# 3. autoteste (sem caixa). Com -Ip 192.168.0.50 também lê uma caixa real, sem alterar nada
powershell -ExecutionPolicy Bypass -File scripts\testar.ps1

# 4. gera o zip para a Release
powershell -ExecutionPolicy Bypass -File scripts\empacotar.ps1
```

**Chave do Launcher Leve:** `android/launcher-leve/keystore.jks` assina o APK e **não vai para o git**. Se ela não existir, o build cria uma nova. Guarde a sua: caixas que já têm o Launcher Leve só aceitam atualização assinada pela mesma chave.

## Estrutura

```
src/                 programa Windows (C#, .NET Framework 4)
  Regras.cs            categorias, travas de segurança, leitura de regras.txt e das respostas da caixa
  Motor.cs             comandos enviados à caixa pelo adb
  Janela.cs            janela principal
  Tutorial.cs, AjusteTela.cs, ControleTv.cs   janelas auxiliares
  Autoteste.cs         testes automáticos (--autoteste [ip])
regras/regras.txt    malware, suspeitos, apps conhecidos, marcas de TV (editável)
android/
  launcher-leve/       tela inicial leve (Java puro, sem Gradle)
  limpeza.sh           vigia que roda na caixa e limpa quando falta RAM/disco
pacote/              arquivos que vão no zip (LEIA.txt, licenças)
scripts/             baixar dependências, compilar, testar, empacotar
docs/                documentação e imagens
```

## Licença

[MIT](LICENSE). O zip inclui componentes de terceiros, cada um com sua licença (veja `licencas\` no pacote):

- **adb**: Android Platform Tools, Google.
- **Terminal Emulator**: Jack Palevich, licença Apache 2.0.
