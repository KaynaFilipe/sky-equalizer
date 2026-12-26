# Sky Equalizer

> Em desenvolvimento. Feito para uso pessoal: os aparelhos e perfis da importação são os do autor.

App para Windows 11 que gerencia os perfis do Equalizer APO. Ele não processa o som: grava os perfis em JSON e gera os arquivos que o APO lê.

- `nucleo/`: perfis, curva, geração dos arquivos do APO, histórico e desfazer.
- `comando/`: `sky.exe`, o comando que o Claude usa. `sky ajuda` lista tudo.
- `janela/`: `SkyEqualizer.exe`, a janela e o menu perto do relógio. `--bandeja` abre só o menu.
- `testes/`: `python3 testes/testar.py`, com cópias dos arquivos reais do APO.

Na janela, escolher um aparelho também troca a saída de som do Windows. Uma saída sem perfil toca o som original até ganhar o primeiro perfil.

O Baseus Bass BC1 tem o botão "Baixa latência". O fone volta desligado a cada conexão, então o app envia o pedido de novo pela porta serial Bluetooth e só mostra o modo como ligado quando o fone confirma. Isso precisa do app aberto, ao menos perto do relógio.

"Amplificar" aumenta o volume de um aparelho além do máximo do Windows, de 100% a 400% (12 dB), em todos os perfis dele. É um ganho somado ao pré-amp no arquivo do APO, sem limitador: som já gravado alto pode distorcer.

As linhas atrás da curva sobem e descem com o som. O app lê só uma cópia do que o Windows toca, com a janela à vista e sem programa em tela cheia. O som não passa por ele.

Compilar: `dotnet build comando -c Release` e `dotnet build janela -c Release`. O programa usa o .NET Framework 4.8.1, que já vem no Windows 11.

O teste da tela roda no Windows do GitHub a cada pull request (`.github/workflows/testes.yml`), com os perfis de exemplo. As fotos da tela ficam nos artefatos da execução.

Os perfis ficam em `Documentos\Sky Equalizer\perfis.json`, com `historico` e `backup` ao lado. No APO, o app só grava `config.txt` e os arquivos `sky-*.txt`.
