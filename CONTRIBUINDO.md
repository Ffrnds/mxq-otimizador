# Contribuindo

Obrigado por ajudar! O jeito mais útil de contribuir é **aumentar a lista de malware e apps conhecidos**.

## Reportar um malware ou app suspeito

Abra uma *issue* com:

- **nome do pacote**: coluna "Pacote" do programa, por exemplo `com.exemplo.servico`;
- **o que ele faz**: instala apps sozinho, mostra anúncios, volta depois de removido, nome falso de sistema…;
- **modelo da caixa e versão do Android**: aparecem no topo do programa;
- se possível, **quem instalou o app**: com a caixa conectada, rode `adb shell pm list packages -i <pacote>`.

Não anexe APKs de malware na issue.

## Editar as regras

Tudo fica em [`regras/regras.txt`](regras/regras.txt). As explicações das seções estão no próprio arquivo.

- `[malware]`: só para pacotes **confirmados** como maliciosos.
- `[suspeitos]`: comportamento duvidoso. Escreva a explicação pensando em quem vai ler na tela.
- `[apps]`: apps legítimos comuns, com uma descrição curta.

Depois de editar, rode o autoteste. Ele avisa se alguma linha foi ignorada, por exemplo um nome de pacote inválido ou uma tentativa de marcar uma parte vital do sistema:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build.ps1
powershell -ExecutionPolicy Bypass -File scripts\testar.ps1
```

## Código

- C# 5 (.NET Framework 4), compilado pelo `csc.exe` do Windows. Por isso não dá para usar `$"..."`, `?.` nem `nameof`.
- Funções que não falam com a caixa ficam em `Regras.cs` e **devem ter teste** em `Autoteste.cs`.
- Todo comando enviado à caixa passa por `Motor.Shell`. Nunca monte um comando com texto vindo da caixa ou do usuário sem validar antes (veja `Regras.PodeMexer` e `RX_PACOTE`).
- Textos da interface em português do Brasil, com acentos.
- O GitHub Actions compila e roda o autoteste em cada pull request.

## Lançar uma versão

1. Atualize `src/Versao.cs`, tanto `Texto` quanto `AssemblyVersion`.
2. `git tag v1.2.3 && git push --tags`.
3. O workflow gera o zip e cria a Release. Se preferir fazer manualmente: `scripts\empacotar.ps1`.
