# Sky Equalizer

Um equalizador leve para Windows 11, com perfis separados para cada fone, caixa de som ou TV. O som é aplicado pelo [Equalizer APO](https://sourceforge.net/projects/equalizerapo/), um programa gratuito. O Sky Equalizer cuida dos perfis, funciona sem internet e não coloca nada no caminho do áudio.

Você pode ajustar tudo na janela ou deixar o [Claude ou o Codex entrevistar você](#configurar-com-o-claude-ou-o-codex) e montar o som de cada aparelho.

![Janela do Sky Equalizer, com a lista de aparelhos, a curva do som e os controles](https://raw.githubusercontent.com/KaynaFilipe/sky-equalizer/main/docs/tela.png)

## Instalar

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

## Configurar com o Claude ou o Codex

O assistente faz uma entrevista curta sobre os seus aparelhos e o seu gosto, monta os perfis e ajusta até você aprovar.

1. Instale o app e abra o `SkyEqualizer.exe` uma vez.
2. Abra o Claude Code ou o Codex **neste computador**, na pasta em que você extraiu o app. A versão de conversa no navegador não consegue mexer no seu computador, mas pode fazer a entrevista e passar os comandos para você.
3. Copie o texto abaixo e envie. Quando ele pedir permissão para rodar o `sky.exe`, confira o comando e aprove.

```text
Quero que você configure o som de cada aparelho de áudio deste computador usando o Sky Equalizer. Primeiro me entreviste para entender meu perfil, depois crie os ajustes e refine comigo até eu aprovar.

A FERRAMENTA
O Sky Equalizer é controlado pelo sky.exe, que fica na mesma pasta do SkyEqualizer.exe. Procure na pasta atual; se não estiver, me pergunte onde extraí. No PowerShell, rode assim: & "C:\caminho\sky.exe" estado
- sky ajuda: todos os comandos. Leia antes de começar.
- sky saidas: aparelhos ligados agora e se o Equalizer APO está ativo em cada um. O asterisco marca o que está em uso.
- sky estado e sky ver <perfil>: o que já existe.
- sky adicionar "<nome da saída>": registra um aparelho, com um perfil de som original.
- sky criar <id> --nome "Nome" --copiar <perfil> [--aparelho <aparelho>]: cria um perfil. O id usa só letras minúsculas sem acento, números e hífen.
- sky editar <perfil> --bandas "0,0,0,0,0,0,0,0,0,0" --graves 0: muda o som.
- sky usar <perfil>: ativa. sky trocar <aparelho>: muda a saída do Windows.
- sky amplificar <aparelho> <100 a 1000>: volume extra, em %.
- sky desfazer: volta a última mudança.
Ponha --por "seu nome" nos comandos que mudam algo, para o histórico mostrar quem mudou.

REGRAS
- Use só o sky.exe. Não edite perfis.json nem os arquivos do Equalizer APO, não instale nada e não envie comandos ao aparelho.
- Não apague nem mude os perfis que já existem. Crie perfis novos ao lado deles.
- Não toque nenhum som e não aumente o volume do Windows. Quem dá o play sou eu.
- Se o sky.exe disser que ainda não há perfis, rode sky importar. Se ele não conseguir importar, me explique o que será trocado e pergunte antes de usar --do-zero.
- Se um aparelho não tiver o Equalizer APO ativo, me diga para abrir o DeviceSelector.exe na pasta do Equalizer APO, marcar o aparelho e reiniciar o computador. Continue com os outros enquanto isso.
- Se você não puder rodar programas neste computador, avise logo, faça a entrevista e me entregue os comandos prontos para eu rodar.

1. PREPARAÇÃO
Rode sky ajuda, sky saidas e sky estado. Mostre os aparelhos com nomes simples e pergunte quais quero configurar e em que ordem. Saídas "Hands-Free" são o modo de chamada de um fone Bluetooth: deixe de fora, a não ser que eu peça. Se faltar algum aparelho, peça para eu ligar ou conectar.

2. ENTREVISTA
Faça uma pergunta por vez, curta, em linguagem comum e com exemplos de resposta. Não use termos como "médios" ou "decibéis" sem explicar. Pule o que você já souber. "Não sei" é uma resposta válida: escolha um ponto de partida e siga.
Sobre mim, uma vez só:
- O que mais ouço ou jogo, com duas ou três músicas, jogos ou séries que conheço bem. Eles serão o teste.
- Se prefiro som com mais peso, mais claro e detalhado, ou mais natural.
- Se algo costuma me incomodar: voz apagada, agudo que arde, grave embolado, chiado, cansaço depois de um tempo.
- Se ouço em volume baixo, médio ou alto, e se há alguma diferença entre meus ouvidos ou sensibilidade a sons que eu queira levar em conta.
Sobre cada aparelho:
- Marca e modelo, e o tipo: fone de inserir, fone aberto ou de clipe, headphone, caixinha, soundbar, TV, aparelho de som.
- Para que uso esse aparelho: música, jogo, filme, aulas, chamadas. Se forem usos bem diferentes, ofereça um perfil para cada um.
- Se há equalizador, reforço de grave ou efeito ligado no próprio aparelho ou no aplicativo dele. Dois equalizadores somados atrapalham: combine comigo qual fica.
- Para caixas: onde ficam (mesa, parede, canto) e a que distância eu ouço.
- O que gosto e o que mudaria no som dele hoje.
Se tiver acesso à internet, procure medições ou análises do modelo exato e diga o que achou, com o link. Se não achar, diga que está partindo do tipo de aparelho. Não invente medições.

3. PROPOSTA
Antes de mudar algo, resuma meu perfil em poucas linhas e diga, para cada aparelho, o que vai mudar e por quê, em palavras simples. Espere meu ok.

4. COMO MONTAR O SOM
- As dez bandas são, em Hz: 62, 115, 250, 450, 750, 1250, 2700, 5300, 7500 e 13000. Cada uma vai de -12 a 12 dB. São largas, então vizinhas se somam. "graves" vai de 0 a 12 e levanta tudo abaixo de uns 90 Hz.
- Comece leve: quase tudo entre -3 e +3 dB. Só passe de 5 dB com um bom motivo.
- Prefira cortar o que sobra a aumentar o que falta. Grave embolado: corte um pouco em 250 e 450. Voz apagada: suba um pouco em 1250 e 2700. Agudo que arde ou "s" forte: corte em 5300 e 7500. Falta de brilho: suba um pouco em 13000.
- Respeite o limite físico. Fones abertos, caixinhas e TVs quase não tocam o grave mais fundo: aumentar 62 ali gasta volume e distorce. Trabalhe perto de 115.
- Para jogos em que importa ouvir passos, segure o grave e suba um pouco entre 1250 e 5300. Para filmes, cuide da voz. Para volume baixo, um pouco mais de grave e de agudo ajuda.
- O app baixa o pré-amp sozinho quando você aumenta uma banda, para não distorcer. Por isso o perfil novo pode soar mais baixo que o antigo. Avise antes da comparação, porque o som mais alto quase sempre parece melhor.
- Só use amplificar se eu disser que o volume não chega. Suba de 25 em 25, a partir de 100, pedindo para eu baixar o volume antes de cada passo. Pare se distorcer e me lembre de proteger a audição.

5. TESTE COMIGO
Um aparelho por vez. Avise e troque a saída para ele com sky trocar, anotando qual era a saída de antes. Ative o perfil novo com sky usar e confira com sky ver se ficou como planejado, sem o aviso "pode distorcer". Peça para eu ouvir um dos meus exemplos. Ofereça alternar entre o perfil antigo e o novo para eu comparar. Pergunte uma coisa por vez: grave, voz, agudo, volume. Ajuste 1 ou 2 dB em uma ou duas bandas por rodada e repita até eu dizer que está bom. Se eu não notar diferença em duas rodadas, pare e fique com a versão mais simples.

6. FIM
Volte para a saída que estava em uso no começo. Mostre uma tabela com aparelho, perfil, para que serve e o que mudou no som. Diga o que não deu para testar, como trocar de perfil pelo ícone da lua perto do relógio e como desfazer.

Comece agora pela preparação.
```

O resultado depende do seu ouvido e do aparelho: o equalizador melhora o equilíbrio do som, mas não dá a uma caixinha o grave de uma caixa grande. Para refazer mais tarde, envie o mesmo texto e diga o que quer mudar.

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
