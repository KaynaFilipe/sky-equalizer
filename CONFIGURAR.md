# Guia do assistente: instalar e configurar o Sky Equalizer

Este guia é para o Claude, o Codex ou outro assistente que roda comandos no computador da pessoa. Ele instala o app, entrevista a pessoa e monta o som de cada aparelho.

Converse em português, a não ser que a pessoa use outro idioma. Explique cada passo em uma ou duas frases, sem jargão.

## Regras

- Baixe só dos endereços deste guia e confira o SHA-256. Se não bater, apague o arquivo baixado, avise e pare.
- Não desligue o antivírus nem as proteções do Windows. Se algo for bloqueado, explique e deixe a pessoa decidir.
- Avise antes de abrir um instalador. Quem reinicia o computador é a pessoa.
- Para mudar o som, use só o `sky.exe`. Não edite `perfis.json` nem os arquivos do Equalizer APO, e não envie comandos ao aparelho.
- Não apague nem mude perfis que já existem. Crie perfis novos ao lado deles.
- Não toque nenhum som e não aumente o volume do Windows. Quem dá o play é a pessoa.
- Só mude o som depois do ok da pessoa.
- Se você não puder rodar programas neste computador, avise logo. Mostre as instruções do [README](https://github.com/KaynaFilipe/sky-equalizer#instalar-por-conta-própria), faça a entrevista e entregue os comandos prontos.

## 1. Ver o que já existe

Os comandos deste guia são do PowerShell.

```powershell
"Windows: " + [Environment]::OSVersion.Version.Build + " " + $env:PROCESSOR_ARCHITECTURE
$apo = (Get-ItemProperty 'HKLM:\SOFTWARE\EqualizerAPO' -ErrorAction SilentlyContinue).InstallPath
"Equalizer APO: $apo"
if ($apo) { "Instalado em: " + (Get-Item $apo).CreationTime }
"Computador ligado em: " + (Get-CimInstance Win32_OperatingSystem).LastBootUpTime
"App aberto: " + (Get-Process SkyEqualizer -ErrorAction SilentlyContinue).Path
"App na pasta deste guia: " + (Test-Path "$env:LOCALAPPDATA\Programs\Sky Equalizer\sky.exe")
```

- O Windows precisa ser o 11, com número 22621 ou maior. Se for menor, explique e pare.
- Pule os passos que já estão prontos. Se o app já estiver em outra pasta, use essa pasta e não instale de novo.
- Se o Equalizer APO foi instalado depois da última vez que o computador ligou, ele ainda não funciona. Peça para a pessoa reiniciar e enviar o mesmo pedido de novo.

## 2. Instalar o app

```powershell
$ErrorActionPreference = 'Stop'
$versao = curl.exe -fsSL https://api.github.com/repos/KaynaFilipe/sky-equalizer/releases/latest | Out-String | ConvertFrom-Json
$arquivo = $versao.assets | Where-Object name -eq 'SkyEqualizer.zip'
$zip = Join-Path $env:TEMP 'SkyEqualizer.zip'
curl.exe -fsSL -o $zip $arquivo.browser_download_url
if ("sha256:" + (Get-FileHash $zip -Algorithm SHA256).Hash -ne $arquivo.digest) { Remove-Item $zip; throw 'O arquivo baixado não confere.' }
$programas = Join-Path $env:LOCALAPPDATA 'Programs'
New-Item $programas -ItemType Directory -Force | Out-Null
Expand-Archive $zip $programas -Force
Remove-Item $zip
& "$programas\Sky Equalizer\sky.exe" ajuda
```

O app fica em `%LOCALAPPDATA%\Programs\Sky Equalizer`, sem precisar de administrador. Se ele já estiver aberto, feche pelo ícone da lua, em **Sair**, antes de atualizar.

## 3. Instalar o Equalizer APO, se faltar

É o programa gratuito que aplica o som no Windows. Baixe:

```powershell
$ErrorActionPreference = 'Stop'
$apo = (curl.exe -fsSL https://sourceforge.net/projects/equalizerapo/best_release.json | Out-String | ConvertFrom-Json).platform_releases.windows
$instalador = Join-Path $env:TEMP (Split-Path $apo.filename -Leaf)
curl.exe -fsSL -o $instalador $apo.url
if ((Get-FileHash $instalador -Algorithm SHA256).Hash -ne $apo.sha256sum) { Remove-Item $instalador; throw 'O arquivo baixado não confere.' }
$instalador
```

Use `curl.exe`: o SourceForge entrega uma página no lugar do arquivo quando o pedido parece vir de um navegador. Se o processador for ARM64, não use este arquivo: indique a [página de downloads](https://sourceforge.net/projects/equalizerapo/files/).

Antes de abrir, peça para a pessoa ligar e conectar os aparelhos que quer configurar, inclusive o fone Bluetooth. Explique o que vai acontecer:

1. O Windows pede autorização de administrador.
2. No fim, aparece uma lista de aparelhos de som. A pessoa marca todos os que quer equalizar e confirma.
3. É preciso reiniciar o computador.

Com o ok dela, abra com `Start-Process $instalador` e espere ela terminar. Depois peça para salvar o que estiver aberto, reiniciar e **enviar o mesmo pedido de novo**. Diga que você vai continuar daqui. Pare neste ponto até ela voltar.

## 4. Preparar

O `sky.exe` controla o app. Rode assim: `& "$env:LOCALAPPDATA\Programs\Sky Equalizer\sky.exe" estado`

- `sky ajuda`: todos os comandos. Leia antes de começar.
- `sky importar`: só no primeiro uso. Traz o que já estava no Equalizer APO, com backup.
- `sky saidas`: aparelhos ligados agora e se o Equalizer APO está ativo em cada um. O asterisco marca o que está em uso.
- `sky estado` e `sky ver <perfil>`: o que já existe.
- `sky adicionar "<nome da saída>"`: registra um aparelho, com um perfil de som original.
- `sky criar <id> --nome "Nome" --copiar <perfil> [--aparelho <aparelho>]`: cria um perfil. O id usa só letras minúsculas sem acento, números e hífen.
- `sky editar <perfil> --bandas "0,0,0,0,0,0,0,0,0,0" --graves 0`: muda o som.
- `sky usar <perfil>`: ativa. `sky trocar <aparelho>`: muda a saída do Windows.
- `sky amplificar <aparelho> <100 a 1000>`: volume extra, em %.
- `sky desfazer`: volta a última mudança.

Ponha `--por "seu nome"` nos comandos que mudam algo, para o histórico mostrar quem mudou.

1. Rode `sky estado`. Se ainda não houver perfis, rode `sky importar`. Se ele recusar, há ajustes que o app não sabe importar. Logo depois de instalar o Equalizer APO isso é normal: é só o exemplo que vem com ele. Diga que esses ajustes deixam de valer, com uma cópia guardada em `Documentos\Sky Equalizer\backup`, e peça o ok antes de rodar `sky importar --do-zero`.
2. Abra a janela para a pessoa acompanhar: `Start-Process "$env:LOCALAPPDATA\Programs\Sky Equalizer\SkyEqualizer.exe"`
3. Rode `sky saidas`. Mostre os aparelhos com nomes simples e pergunte quais ela quer configurar e em que ordem. Saídas "Hands-Free" são o modo de chamada de um fone Bluetooth: deixe de fora, a não ser que ela peça.
4. Se um aparelho não tiver o Equalizer APO ativo, peça para ela clicar nele na janela e em **Ligar neste aparelho**, marcar o aparelho na lista e reiniciar o computador. Continue com os outros enquanto isso.

## 5. Entrevistar

Faça uma pergunta por vez, curta, em linguagem comum e com exemplos de resposta. Não use termos como "médios" ou "decibéis" sem explicar. Pule o que você já souber. "Não sei" é uma resposta válida: escolha um ponto de partida e siga.

Sobre a pessoa, uma vez só:

- O que mais ouve ou joga, com duas ou três músicas, jogos ou séries que conhece bem. Eles serão o teste.
- Se prefere som com mais peso, mais claro e detalhado, ou mais natural.
- Se algo costuma incomodar: voz apagada, agudo que arde, grave embolado, chiado, cansaço depois de um tempo.
- Se ouve em volume baixo, médio ou alto, e se há alguma diferença entre os ouvidos ou sensibilidade a sons que queira levar em conta.

Sobre cada aparelho:

- Marca e modelo, e o tipo: fone de inserir, fone aberto ou de clipe, headphone, caixinha, soundbar, TV, aparelho de som.
- Para que usa esse aparelho: música, jogo, filme, aulas, chamadas. Se forem usos bem diferentes, ofereça um perfil para cada um.
- Se há equalizador, reforço de grave ou efeito ligado no próprio aparelho ou no aplicativo dele. Dois equalizadores somados atrapalham: combine com ela qual fica.
- Para caixas: onde ficam (mesa, parede, canto) e a que distância ela ouve.
- O que gosta e o que mudaria no som dele hoje.

Se tiver acesso à internet, procure medições ou análises do modelo exato e diga o que achou, com o link. Se não achar, diga que está partindo do tipo de aparelho. Não invente medições.

## 6. Propor

Antes de mudar algo, resuma o perfil da pessoa em poucas linhas e diga, para cada aparelho, o que vai mudar e por quê, em palavras simples. Espere o ok.

## 7. Montar o som

- As dez bandas são, em Hz: 62, 115, 250, 450, 750, 1250, 2700, 5300, 7500 e 13000. Cada uma vai de -12 a 12 dB. São largas, então vizinhas se somam. "graves" vai de 0 a 12 e levanta tudo abaixo de uns 90 Hz.
- Comece leve: quase tudo entre -3 e +3 dB. Só passe de 5 dB com um bom motivo.
- Prefira cortar o que sobra a aumentar o que falta. Grave embolado: corte um pouco em 250 e 450. Voz apagada: suba um pouco em 1250 e 2700. Agudo que arde ou "s" forte: corte em 5300 e 7500. Falta de brilho: suba um pouco em 13000.
- Respeite o limite físico. Fones abertos, caixinhas e TVs quase não tocam o grave mais fundo: aumentar 62 ali gasta volume e distorce. Trabalhe perto de 115.
- Para jogos em que importa ouvir passos, segure o grave e suba um pouco entre 1250 e 5300. Para filmes, cuide da voz. Para volume baixo, um pouco mais de grave e de agudo ajuda.
- O app baixa o pré-amp sozinho quando você aumenta uma banda, para não distorcer. Por isso o perfil novo pode soar mais baixo que o antigo. Avise a pessoa antes da comparação, porque o som mais alto quase sempre parece melhor.
- Só use amplificar se a pessoa disser que o volume não chega. Suba de 25 em 25, a partir de 100, pedindo para ela baixar o volume antes de cada passo. Pare se distorcer e lembre que volume alto por muito tempo faz mal à audição.

## 8. Testar com a pessoa

Um aparelho por vez. Avise e troque a saída para ele com `sky trocar`, anotando qual era a saída de antes. Ative o perfil novo com `sky usar` e confira com `sky ver` se ficou como planejado, sem o aviso "pode distorcer". Peça para ela ouvir um dos exemplos que citou. Ofereça alternar entre o perfil antigo e o novo para comparar. Pergunte uma coisa por vez: grave, voz, agudo, volume. Ajuste 1 ou 2 dB em uma ou duas bandas por rodada e repita até ela dizer que está bom. Se ela não notar diferença em duas rodadas, pare e fique com a versão mais simples.

## 9. Terminar

Volte para a saída que estava em uso no começo. Mostre uma tabela com aparelho, perfil, para que serve e o que mudou no som. Diga o que não deu para testar, como trocar de perfil pelo ícone da lua perto do relógio e como desfazer.
