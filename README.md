# Sky Equalizer

Um equalizador leve para Windows 11, com perfis separados para cada fone, caixa de som ou TV. O som é aplicado pelo [Equalizer APO](https://sourceforge.net/projects/equalizerapo/), um programa gratuito. O Sky Equalizer cuida dos perfis, funciona sem internet e não coloca nada no caminho do áudio.

O jeito mais fácil de começar é [enviar um texto ao Claude ou ao Codex](#instalar-e-configurar-com-o-claude-ou-o-codex): ele instala o app, entrevista você e monta o som de cada aparelho. Também dá para fazer tudo pela janela.

![Janela do Sky Equalizer, com a lista de aparelhos, a curva do som e os controles](https://raw.githubusercontent.com/KaynaFilipe/sky-equalizer/main/docs/tela.png)

## Instalar e configurar com o Claude ou o Codex

O assistente baixa e instala tudo, faz uma entrevista curta sobre os seus aparelhos e o seu gosto, monta os perfis e ajusta até você aprovar.

1. Abra o Claude Code ou o Codex **no seu computador**. No aplicativo do Claude para Windows, é a aba **Code**, com o ambiente **Local** e qualquer pasta (precisa de um plano pago). A conversa comum, no navegador ou no celular, não consegue instalar programas.
2. Copie o texto abaixo e envie.
3. Confira e aprove os pedidos de permissão. Se o Equalizer APO ainda não estiver instalado, você marca os seus aparelhos na lista dele e reinicia o computador. Depois, envie o mesmo texto de novo: ele continua de onde parou.

```text
Instale o Sky Equalizer neste computador e configure o som dos meus aparelhos.

Siga o guia oficial: https://raw.githubusercontent.com/KaynaFilipe/sky-equalizer/main/CONFIGURAR.md
Baixe o arquivo com curl.exe e leia inteiro antes de começar, sem usar um resumo. Se parte já estiver instalada, continue de onde parou.

Pode baixar o Sky Equalizer e, se faltar, o Equalizer APO, só dos endereços do guia. Me avise antes de abrir um instalador ou reiniciar o computador. Depois me entreviste, uma pergunta por vez, e só mude o som com o meu ok.
```

O passo a passo que o assistente segue está em [CONFIGURAR.md](CONFIGURAR.md), para você ler antes, se quiser.

O resultado depende do seu ouvido e do aparelho: o equalizador melhora o equilíbrio do som, mas não dá a uma caixinha o grave de uma caixa grande. Para refazer mais tarde, envie o mesmo texto e diga o que quer mudar.

## Instalar por conta própria

Precisa do Windows 11 (versão 22H2 ou mais nova), 64 bits.

1. Instale o [Equalizer APO](https://sourceforge.net/projects/equalizerapo/). Durante a instalação ele mostra a lista de aparelhos de som: marque todos os que você quer equalizar. Um fone Bluetooth precisa estar conectado para você achá-lo com facilidade.
2. Reinicie o computador.
3. Baixe o **[SkyEqualizer.zip](https://github.com/KaynaFilipe/sky-equalizer/releases/latest/download/SkyEqualizer.zip)** e extraia numa pasta fixa, como `Documentos\Programas\Sky Equalizer`. Não abra de dentro do zip.
4. Abra o `SkyEqualizer.exe`.

O Windows pode mostrar "O Windows protegeu o computador", porque o programa não tem assinatura digital paga. Se você baixou daqui, clique em **Mais informações** e em **Executar assim mesmo**. Cada versão publicada traz o código SHA-256 do arquivo, para quem quiser conferir.

Na primeira vez, o app copia os arquivos atuais do Equalizer APO para `Documentos\Sky Equalizer\backup`. Se conseguir importar os seus ajustes, o som continua igual. Se não conseguir, ele pergunta antes de começar com o som original.

## Usar

- **Aparelho:** escolher um aparelho também troca a saída de som do Windows. Um aparelho sem perfil toca o som original.
- **Perfis:** o botão `+` cria um perfil novo, do zero ou igual a outro. Dá para ter um para jogo, um para música e um para filmes.
- **Desfazer:** volta qualquer mudança, inclusive as feitas pelo Claude ou pelo Codex.
- **Amplificar:** aumenta o volume de um aparelho além do máximo do Windows, de 100% a 1000%. Suba aos poucos: não há proteção contra distorção, e volume alto por muito tempo faz mal à audição.
- **Perto do relógio:** fechar a janela deixa o app no ícone da lua. O menu dele troca de perfil e de aparelho, e liga o início com o Windows.

Se aparecer "O Equalizer APO não está ligado neste aparelho", clique em **Ligar neste aparelho**, marque o aparelho na lista e reinicie o computador.

O botão **Baixa latência** só aparece no Baseus Bass BC1, o único fone em que esse comando foi testado.

## Desinstalar

1. No ícone da lua, clique em **Não iniciar com o Windows** (se estiver ligado) e em **Sair**.
2. Para voltar ao som de antes, copie os arquivos de `Documentos\Sky Equalizer\backup` (a pasta mais antiga) para `C:\Program Files\EqualizerAPO\config`.
3. Apague a pasta do app. Seus perfis ficam em `Documentos\Sky Equalizer`.

O Equalizer APO sai pelas Configurações do Windows, como qualquer programa.

## Para quem programa

- `nucleo/`: perfis, curva, arquivos do APO, histórico e desfazer.
- `comando/`: `sky.exe`, usado pelos assistentes. `sky ajuda` lista tudo.
- `janela/`: `SkyEqualizer.exe`, a janela e o menu perto do relógio. `--bandeja` abre só o menu.
- `testes/`: `python3 testes/testar.py`, com cópias de arquivos do APO. Fora do Windows, usa o Mono.

Compilar: `dotnet build comando -c Release` e `dotnet build janela -c Release`. O programa usa o .NET Framework 4.8.1, que já vem no Windows 11 desde a versão 22H2.

Os perfis ficam em `Documentos\Sky Equalizer\perfis.json`. No APO, o app só grava `config.txt` e os arquivos `sky-*.txt`. As linhas atrás da curva leem só uma cópia do que o Windows toca, com a janela à vista e sem programa em tela cheia.

A baixa latência do Baseus BC1 é um pedido enviado pela porta serial Bluetooth a cada conexão, porque o fone volta desligado. O app só mostra o modo como ligado quando o fone confirma.

Cada pull request compila o app e testa a tela no Windows do GitHub; as fotos ficam nos artefatos da execução. Quando a `main` recebe uma versão nova em `Directory.Build.props`, o mesmo teste roda e o download é publicado sozinho.

Licença [MIT](LICENSE).
