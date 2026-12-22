# Sky Equalizer

> Em desenvolvimento. Feito para uso pessoal: os aparelhos e perfis da importação são os do autor.

App para Windows 11 que gerencia os perfis do Equalizer APO. Ele não processa áudio: grava os perfis em JSON e gera os arquivos que o APO lê.

- `nucleo/`: perfis, curva, geração dos arquivos do APO, histórico e desfazer.
- `comando/`: `sky.exe`, o comando que o Claude usa. `sky ajuda` lista tudo.
- `janela/`: `SkyEqualizer.exe`, a janela e o menu perto do relógio. `--bandeja` abre só o menu.
- `testes/`: `python3 testes/testar.py`, com cópias dos arquivos reais do APO.

Compilar: `dotnet build comando -c Release` e `dotnet build janela -c Release`. O programa usa o .NET Framework 4.8.1, que já vem no Windows 11.

O teste da tela roda no Windows do GitHub a cada pull request (`.github/workflows/testes.yml`), com os perfis de exemplo. As fotos da tela ficam nos artefatos da execução.

Os perfis ficam em `Documentos\Sky Equalizer\perfis.json`, com `historico` e `backup` ao lado. No APO, o app só grava `config.txt` e os arquivos `sky-*.txt`.
