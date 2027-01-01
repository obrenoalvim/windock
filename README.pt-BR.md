<div align="center">

<img src=".github/logo.svg" alt="Logo do WinDock" width="120" height="120">

# WinDock

**Um PC com Windows. Um dock para cada momento.**<br>
Um dock de vidro para o Windows com ambientes, widgets ao vivo e a lente de ampliação do Mac. Apps de trabalho das 9 às 18, jogos depois, cada um com o seu dock. Ele pode até substituir a barra de tarefas.

[![Baixar WinDock.exe](https://img.shields.io/badge/Baixar-WinDock.exe-FFB547?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/obrenoalvim/windock/releases/latest/download/WinDock.exe)

[![Licença: MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-FFB547)](LICENSE)
[![GitHub stars](https://img.shields.io/github/stars/obrenoalvim/windock?style=flat&logo=github&color=3b9eff)](https://github.com/obrenoalvim/windock/stargazers)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](src/WinDock/WinDock.csproj)
[![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows&logoColor=white)](#faq)

[English](README.md) · **Português**

[Instalar](#instalar) · [Primeiros passos](#primeiros-passos) · [O dock](#o-dock) · [Widgets](#widgets) · [Atalhos](#atalhos) · [Ambientes](#ambientes) · [FAQ](#faq) · [Compilar](#compilar) · [Site](https://windock-app.vercel.app/pt-br/)

<img src=".github/demo.gif" alt="WinDock demo: icons grow under the pointer and each environment swaps the dock" width="860">

</div>

---

O WinDock desenha o próprio dock na borda de cada tela que você escolher (embaixo, em cima, esquerda ou direita): seus apps, pastas e widgets numa barra de vidro, com o ícone sob o ponteiro crescendo como no Mac. Cada **ambiente** (Trabalho, Jogos, Estudos, Fim de semana...) tem seus apps, widgets e cor, e troca por horário, pela roda do mouse ou por atalho. A troca é instantânea.

Inspirado no [PrimoDock](https://dock.oprimo.dev/) para macOS. Gratuito e de código aberto.

## Instalar

Você não precisa instalar o .NET nem mais nada. É um arquivo só.

1. **Baixe** o [`WinDock.exe`](https://github.com/obrenoalvim/windock/releases/latest/download/WinDock.exe) (uns 75 MB, tudo incluso). Precisa do Windows 10 versão 2004 ou mais novo.
2. **Dê dois cliques.** Se o Windows mostrar uma tela azul "O Windows protegeu seu PC", clique em **Mais informações** e depois em **Executar assim mesmo**. Essa tela aparece porque o arquivo ainda não tem assinatura digital.
3. **O dock aparece** em todas as telas com um tour de boas-vindas que arruma seus apps, jogos e o visual em dois minutos. Repita quando quiser pelo menu da bandeja. O WinDock também coloca um ícone na bandeja do sistema.
4. A partir daí ele inicia com o Windows. Desligue na aba **Dock**, no menu do dock ou no menu da bandeja se preferir.

Para remover: clique com o botão direito no dock, escolha **Sair** e apague o `WinDock.exe` e a pasta `%APPDATA%\WinDock`.

## Primeiros passos

1. Abra as configurações (botão direito no dock, ícone da bandeja ou `Ctrl+Alt+W`). O app abre em inglês: clique em **PT** no canto superior direito. A aba **Ambientes** tem um cartão por ambiente.
2. Clique em **+ Programa** em um cartão e escolha apps, apps da Microsoft Store, jogos da Steam, Epic, GOG, EA, Ubisoft e Battle.net, ou uma **Pasta...** para empilhar no dock (a de Downloads é uma boa).
3. Ligue os **widgets** que quiser naquele ambiente: relógio, relógio mundial, clima, música, uso do Claude, Pomodoro, cronômetro, timer, treino intervalado, contagem regressiva, progresso, atividade, velocidade da rede, bateria, disco, site no ar, bateria de periféricos, microfone, nota, tarefas, água, cotação, lembretes, tempo de uso, RigDeck, jogos da Steam, Epic, GOG, EA, Ubisoft e Battle.net, desinstalador, conversor, prateleira, limpeza, conta-gotas, textos prontos, área de transferência, conversor de unidades, calculadora, gerador de senhas, QR Code, capturas de tela e manter acordado.
4. Em **Agenda**, escolha os dias e horários em que o ambiente fica ativo. Ou pule isso e troque na mão: role a roda do mouse sobre o dock, use `Ctrl+Alt+1..9` ou escolha no menu do dock (botão direito no vidro). Em **Ligar quando abrir**, escolha programas que ligam o ambiente enquanto estiverem abertos.

Os programas do cartão **Sempre fixos** aparecem em todos os ambientes, antes dos outros.

## O dock

- **Lente de ampliação.** O ícone sob o ponteiro cresce a partir da base, passa da borda do vidro e empurra os vizinhos. Escolha o efeito (nenhum, escala, ampliação), a força, a largura da lente e o tamanho dos ícones na aba **Dock**.
- **Apps abertos.** Um ponto sob o ícone indica app aberto; a barrinha colorida marca a janela da frente. Apps abertos que você não fixou aparecem depois de um divisor, então o dock também funciona como barra de tarefas. Um programa dividido em vários exes com o mesmo ícone (Google Play Games) ocupa um lugar só, e atalhos como o do Discord acendem o ícone que você fixou.
- **Contador de não lidas.** Um número vermelho no ícone do WhatsApp, Teams, Email e de qualquer app que põe um contador na barra do Windows, e em janelas cujo título começa com um número, como "(3) WhatsApp" no navegador. Um app que pisca o botão na barra para pedir atenção ganha um ponto.
- **Prévias ao vivo.** Pare o ponteiro num app aberto para ver cada janela dele ao vivo, com o botão de fechar.
- **Pilhas de pastas.** Uma pasta fixada abre como uma grade com os arquivos mais novos. A de Downloads mostra quantos arquivos novos chegaram. Arraste um arquivo da pilha para qualquer app.
- **Ambientes.** Cada um tem seus apps, widgets e cor. O dock muda de cor ao trocar, e um selo mostra o ambiente novo.
- **Janelas seguem o ambiente** (opcional). Ao trocar, as janelas do ambiente anterior saem da frente e voltam quando você voltar. Os programas sempre fixos ficam visíveis em todos.
- **Todas as telas.** Por padrão o dock aparece em cada monitor, ou só no que você escolher, e acompanha monitores que entram e saem. Com **Cada tela com seu próprio dock**, cada tela lista as janelas abertas nela e pode ficar em um ambiente próprio (gire a roda ou clique com o botão direito no dock daquela tela).
- **O básico do Windows fica.** Quando a barra do Windows não está à vista (substituída, ou em ocultar automaticamente), o dock traz Iniciar, o status da internet (nome e sinal do Wi-Fi, Ethernet, sem internet), o volume, a bateria com tempo restante, o relógio e o calendário, os ícones da bandeja e mostrar área de trabalho. O Iniciar fica na ponta esquerda, como no Windows, e o resto junto na direita. Rede, som, microfone e bateria ficam numa pílula só, como no Windows 11; clique no microfone para mutar. O botão `^` lista os apps da bandeja, para abrir ou encerrar sem a barra do Windows.
- **Som.** Role sobre o alto-falante para mudar o volume, clique do meio para silenciar, clique para um painel com o volume, cada dispositivo de saída para trocar com um clique (caixas, fones, monitor), o mixer e as configurações de som.
- **Volume por app.** O mesmo painel tem um controle para cada app que toca som, mais os sons do sistema. Clique com o botão direito numa saída para favoritá-la; dois cliques no ícone do volume alternam entre os favoritos.
- **Configurações rápidas.** Um painel com Wi-Fi, Bluetooth, luz noturna, não perturbe, projetar e brilho da tela, sem abrir as configurações do Windows.
- **Visuais.** Estilos de ícone (original, placa, squircle, vidro, monocromático, duotone, cinza) e de widget (colorido, igual ao dock, cor do ambiente, grafite).
- **Substituir a barra de tarefas** (opcional). A barra do Windows some de vez enquanto o WinDock roda. O botão `^` mostra a barra por um momento, com os ícones da bandeja.
- **Seguro por padrão.** A barra de tarefas, o espaço reservado na tela e qualquer janela escondida voltam quando o WinDock fecha. Se o WinDock cair, um pequeno processo vigia devolve tudo.
- **Reservar espaço na tela** para janelas maximizadas pararem no dock, ou **ocultar automaticamente** para ele sumir até o ponteiro encostar na borda da tela.
- **Sabe quando é tela cheia.** O dock sai da frente enquanto um jogo ou vídeo roda em tela cheia.
- Grupos de programas: junte até 12 fixados num ícone só com **Agrupar com o próximo** no menu do ícone, e clique nele para escolher um.
- Fundo e som: cada ambiente pode trocar o papel de parede e a saída de som quando você entra nele. Um botão devolve o seu papel de parede.
- Posição das janelas: cada ambiente pode lembrar onde ficam as janelas dele e arrumar quando você pedir, ao entrar ou quando os programas abrem. Com Desfazer, e nunca por cima de jogo em tela cheia.
- Quinze temas na aba **Dock**: Escuro, Claro, Meia-noite, Neon, Canarinho, Aqua, Pôr do sol, Papel, Floresta, Café, Cereja, Menta, Lavanda, Alto contraste e Flutuante (sem barra, ícones sobre a área de trabalho). Ou monte **Meu tema**: cores da barra, transparência, borda, arredondamento e bolinha, com a cor do texto escolhida para dar leitura e um texto curto para passar o tema a outra pessoa. Qualquer monitor, arraste arquivos ou programas para o dock para fixá-los, e ícones demais encolhem para caber.

## Widgets

| Widget | O que mostra | Clique | Mais |
|---|---|---|---|
| Relógio | Hora e data | Abre o calendário e as notificações | Some quando o dock já mostra o relógio do Windows |
| Clima | Temperatura e condição, azul de dia e anil à noite | Painel com sensação térmica, máxima e mínima e as próximas horas | Digite a cidade no card do ambiente, ou deixe vazio para usar a localização do Windows; dados do Open-Meteo |
| Música | O que toca no Spotify, no navegador ou em qualquer player: quadrado, a capa; largo, a capa, título, artista e progresso com play e pausa, ou com todos os controles (como no PrimoDock), ou sobre a capa desfocada | Painel com todos os players com mídia, lado a lado, cada um com anterior, play e próxima, e a letra acompanhando a música (desligada por padrão; envia o nome da música e do artista para lrclib.net) | Some quando nada está tocando |
| Uso do Claude | A sessão de 5 horas e a semana de 7 dias do seu plano do Claude | Painel com a renovação, o ritmo da semana, atualizar e as sessões abertas do Claude Code com o estado delas | Fica vermelho a partir de 90%; avisa em 80% e 95%; precisa do Claude Code logado no PC. Aviso opcional quando uma sessão espera por você ou termina (acrescenta quatro hooks ao `settings.json` do Claude Code; desliga no mesmo painel) |
| Pomodoro | 25 min de foco, 5 de pausa, 15 a cada quatro | Inicia ou pausa | Conta os ciclos feitos hoje; botão direito zera ou escolhe o modo; avisa no fim. O modo **Inteligente** espera você ficar 8 segundos sem digitar nem usar o mouse, mostra o tempo extra e soma 25% dele à pausa; o **Clássico** pausa quando o tempo acaba. O modo se escolhe no cartão do ambiente ou com o botão direito |
| Cronômetro | Tempo decorrido | Inicia ou pausa | Botão direito marca volta ou zera; guarda o tempo depois de reiniciar |
| Calendário | O dia de hoje e o mês, com um ponto nos dias com evento | Abre o mês; clique num dia para ver os eventos dele | Feriados nacionais do Brasil como opção; link de uma agenda iCal (Google Agenda, Outlook); setas ou a roda trocam o mês |
| Timer | Contagem regressiva com anel | Inicia ou pausa | Role para ajustar os minutos, que ficam salvos; avisa no fim, mesmo em outro ambiente ou depois de reiniciar |
| Treino intervalado | Quanto falta na fase e a série | Painel para iniciar, pausar, pular ou recomeçar | Preparo, esforço, descanso e séries à sua escolha; som a cada troca e aviso no fim |
| Notícias | Quantas manchetes são novas | Painel com até 15 manchetes de um feed RSS ou Atom; clique para abrir | Uma leitura a cada 10 minutos, só com o widget no dock |
| GitHub | Quantas pull requests e issues esperam por você | Painel com as revisões pedidas, as pull requests de outras pessoas nos seus repositórios e as verificações falhando; clique para abrir | Precisa do [GitHub CLI](https://cli.github.com) logado (`gh auth login`). Usa o seu login, não guarda token; uma leitura a cada 10 minutos, só com o widget no dock |
| Site no ar | Se um site responde e em quanto tempo | Painel com as últimas 20 consultas, consultar agora e abrir o site | Uma consulta por minuto, só com o widget no dock; pode avisar quando o site cai e quando volta |
| Contagem regressiva | Dias até uma data | | Data e nome no cartão do ambiente; Natal por padrão |
| Relógio mundial | A hora em outra cidade e a diferença para a sua | | Cidade e formato de 12 ou 24 horas nas configurações dele |
| Progresso | Quanto do dia já foi | Alterna dia, semana, mês, ano | |
| Atividade | Uso de processador e memória | | |
| Velocidade da rede | Download e upload agora | | |
| Bateria | Carga, ou na tomada | | Tempo restante na dica |
| Disco | Um anel com o espaço usado e a letra da unidade | Painel com todas as unidades; clique em uma para mostrar no dock, ou abra no Explorador | Avisa uma vez quando a unidade mostrada fica com menos de 10% livre |
| Servidores locais | Quantos servidores de desenvolvimento estão abertos | Painel com porta, programa e pasta do projeto; clique em um para abrir no navegador, copie o endereço ou encerre | Mostrar todas as portas lista todo programa que escuta; nada é gravado |
| Periféricos | Bateria de dispositivos Bluetooth e de mouses e teclados Logitech (pelo receptor) | Painel com a carga e o estado de carregamento de cada um | Avisa quando um está acabando |
| Nota | Um recado curto que fica no dock; quadrada, um post-it com o texto | Abre um editor | Salva junto com o ambiente |
| Microfone | Se o microfone está ligado | Muta ou desmuta | Fica vermelho quando mutado |
| Tarefas | Quantas faltam e a próxima; quadrado, o número com um anel do que já foi feito | Painel para adicionar (digite e Enter), concluir e remover tarefas, e limpar as concluídas | Salvas junto com o ambiente |
| Lembretes | Um sino com a hora do próximo | Painel com a lista, e texto, hora e "Todo dia" para adicionar | Até 20, salvos sem criptografia. Avisa com o dock escondido ou com outro ambiente aberto; se o PC estava desligado, o aviso vem quando o WinDock abre |
| Hábitos | Um anel com quantos hábitos já foram feitos hoje | Painel para marcar hoje ou corrigir um dos últimos 7 dias, com a sequência de cada hábito | Vira o dia sozinho à meia-noite |
| Tempo de uso | O tempo de PC de hoje | Painel com hoje, ontem e os 8 programas mais usados do dia | Para de contar depois de 5 minutos sem uso (2 horas em tela cheia). Guarda só o nome do programa e o tempo, por 7 dias, neste PC |
| Água | Copos de água de hoje e a meta | Soma um copo | Role para somar ou tirar; zera à meia-noite e avisa quando você bate a meta (8 copos, ou a sua) |
| Cotação | Uma moeda em outra e a variação desde o dia útil anterior | Inverte o par | Moedas nas configurações dele; valores diários do Banco Central Europeu, pelo frankfurter.dev |
| RigDeck | A marca do RigDeck e quantos atalhos você tem | Painel com os controles do PC (microfone, volume, mídia, bloquear, captura de tela) e seus atalhos: um app, um site, um comando, uma combinação de teclas, um som, ou um combo que faz várias coisas de uma vez, cada app no monitor que você escolher ou em tela cheia | O [RigDeck](https://github.com/obrenoalvim/rigdeck) como widget, sem precisar de servidor. Botão direito num atalho fecha o que ele abriu; um atalho para uma pasta lista os arquivos dela; salvo junto com o ambiente |
| Jogos da Steam | A logo da Steam e quantos jogos estão instalados | Painel com busca; clique num jogo para abrir | **Instalados** ou **Todos**: Todos lista também os jogos que você tem e não instalou (o clique instala; precisa dos detalhes dos jogos públicos na Steam) |
| Jogos da Epic | A logo da Epic e quantos jogos estão instalados | Painel com busca; clique num jogo para abrir | Só os instalados, porque a Epic guarda o resto da biblioteca atrás do login |
| Jogos da GOG, EA, Ubisoft e Battle.net | A logo do launcher e quantos jogos estão instalados | Painel com busca; clique num jogo para abrir | Só os instalados, lidos dos registros de cada launcher no registro do Windows. Mesmo painel da Steam e da Epic |
| Desinstalador | Uma área para soltar | Solte apps do dock, atalhos ou arquivos nele | Acha cada programa no registro, na Loja ou na Steam e desinstala numa fila; as sobras vão para a Lixeira |
| Conversor | Uma área para soltar | Solte imagens, vídeo, áudio ou documentos nele e escolha um formato | FFmpeg, LibreOffice e pdftotext fazem o trabalho numa fila com progresso; a cópia fica ao lado do original. Quem falta (FFmpeg ou LibreOffice) pode ser instalado com o winget |
| Prateleira | Uma área para soltar, com os arquivos que guarda | Solte arquivos de qualquer pasta e arraste todos de uma vez, ou copie para colar com `Ctrl+V` | Os arquivos continuam onde estão |
| Manter acordado | Uma xícara, com o tempo que falta | Clique para o PC não dormir e a tela não apagar; role para escolher 30 min, 1, 2 ou 4 horas | Sempre começa desligado ao abrir o WinDock e para quando o widget sai do dock |
| Calculadora | Um ícone de calculadora | Painel com um campo para a conta e o resultado enquanto você digita; Enter copia | Entende `200 + 10%`, potência e parênteses, com vírgula ou ponto. Lembra as últimas 5 até fechar o WinDock |
| Sorteio | Um ícone e o último resultado | Painel com moeda, dado ou sorteio de uma lista | Dado de 2 a 100 lados; a lista pode tirar quem já saiu |
| Placar | Os dois maiores placares | Painel com 2 a 6 participantes, zerar e desfazer | Passo de 1, 5 ou 10; nomes e pontos continuam depois de reiniciar |
| Energia | Um ícone, ou quanto falta para o PC desligar | Painel para bloquear, suspender, sair, reiniciar ou desligar | Desligar, suspender ou bloquear em 1 a 720 minutos, com aviso um minuto antes; fechar o WinDock cancela |
| Contador | O número do primeiro contador | Painel para contar para cima e para baixo, até 6 contadores | Passo próprio de 1 a 1000; cada um pode zerar todo dia |
| Área de transferência | Um ícone de prancheta | Painel com os últimos 20 textos copiados; clique em um para copiar de novo e fixe os que quiser guardar | Fica só na memória e some ao fechar o WinDock. Até 10 fixados são salvos, sem criptografia. Cópias que gerenciadores de senha marcam como privadas são ignoradas |
| Busca rápida | Uma lupa | Caixa de busca de programas, jogos, janelas, ambientes e textos prontos, também em `Ctrl+Alt+F` |  |
| Textos prontos | Um ícone de copiar | Painel com os seus textos salvos; clique em um para copiar | Até 30 textos, salvos sem criptografia, então não é lugar para senha |
| Gerador de senhas | Um ícone de cadeado | Painel com uma senha pronta, de 8 a 64 caracteres, e quais caracteres usar | A senha nunca é salva, e a cópia fica fora do histórico da área de transferência do Windows |
| QR Code | Um ícone de QR Code | Painel com a caixa de texto e o código, pronto para a câmera do celular; dá para copiar a imagem | Até 213 caracteres (acentos contam como dois). Feito no PC, nada vai para a internet e o texto não é salvo |
| Capturas de tela | Um ícone de câmera | Painel com as 12 últimas capturas da pasta do Windows: clique para copiar, arraste para usar o arquivo em outro programa | Abre a pasta |
| Fotos | Uma foto de uma pasta sua, trocando a cada 1, 5, 15, 30 ou 60 minutos | Painel com a foto inteira, anterior, próxima, abrir, mostrar na pasta e escolher pasta. Só leitura; foto que está só na nuvem é ignorada | Roda do mouse troca a foto |
| Conversor de unidades | Um ícone de duas setas | Painel que converte comprimento, massa, temperatura, volume, área, velocidade e dados enquanto você digita | Clique no resultado para copiar |
| Conta-gotas | A última cor escolhida | Pega uma cor de qualquer tela; clique ou Enter copia o código, Esc cancela, as setas andam um pixel | A dica mostra as últimas oito cores |
| Copiar texto da tela | Um ícone | Clique, marque uma área e o texto é copiado, lido pelo Windows, sem internet; Esc cancela | Botão direito, Últimos textos lista os cinco últimos, só na memória |
| Limpeza | Uma vassoura | Procura na Lixeira, arquivos temporários antigos, atalhos quebrados, dumps de falha, caches de navegador e de desenvolvimento e instaladores antigos em Downloads | Limpa só o que você marcar, depois de um segundo clique |

**Opções, por widget.** Clique com o botão direito num widget e escolha **Configurações** para abrir as opções dele numa tela própria, cada uma com uma explicação de uma linha: Pomodoro (tempo de foco, pausa curta e longa, rodadas até a pausa longa, iniciar o próximo foco sozinho e, no modo Inteligente, o tempo parado e o bônus na pausa), Timer (tempo), Relógio (24 ou 12 horas, segundos), Clima (°C ou °F), Claude (os dois avisos de uso e o visual de alerta) e Periféricos (limite de bateria baixa). Os valores ficam numa faixa segura, e cada ambiente guarda os seus. No Pomodoro, a mesma tela começa com o Clássico e o Inteligente lado a lado, cada um com a linha do tempo e o que ele faz, e você escolhe clicando no cartão.

**Quadrado ou largo, por widget.** Clique com o botão direito num widget da dock e escolha **Quadrado** ou **Largo**. O quadrado tem o tamanho de um ícone: o valor principal, um anel para progresso e timers, dois anéis para o Claude (a sessão de 5h por fora, a semana por dentro), a capa para a música. O largo mostra mais detalhes. A música tem três versões largas: **Largo, só pausa**, **Largo com controles** e **Capa de fundo**. Os widgets que você nunca ajustou seguem **Widgets quadrados por padrão**, na aba **Dock** (ligado por padrão; a nota fica larga, a não ser que você escolha quadrado). O card do ambiente também mostra o tamanho de cada widget.

**Reorganizar.** Arraste um widget pelo dock para mudar de lugar, ou clique nele com o botão direito e escolha **Mover para a esquerda** ou **Mover para a direita**. A ordem é salva junto com o ambiente.

Os widgets continuam rodando quando você troca de ambiente, então um Pomodoro iniciado no trabalho termina na hora certa.

## Atalhos

| Teclas | O que faz |
|---|---|
| `Ctrl+Alt+W` | Abrir ou ocultar as configurações |
| `Ctrl+Alt+1` ... `9` | Trocar para o 1º ... 9º ambiente |
| `Win+1` ... `9` | Com a barra substituída: abre o 1º ... 9º app da dock, como um clique (`Win+Shift`: nova janela) |
| `Ctrl+Alt+F` | Busca rápida: digite para abrir programas, jogos, janelas e ambientes, copiar um texto pronto ou fazer uma conta. `Enter` abre, `Ctrl+Enter` abre outra janela, `Esc` volta |
| `Ctrl+Alt+B` | Usar o dock pelo teclado: setas, `Home` e `End` andam, uma letra pula para um nome, `Enter` abre, `Shift+F10` mostra o menu, `Esc` volta para onde você estava |
| `Esc` | Fechar as configurações (o app continua rodando) |

| Mouse no dock | O que faz |
|---|---|
| Clique num app | Abre, traz a janela para a frente, ou minimiza se ela já está na frente. Várias janelas: mostra todas para escolher |
| `Shift`+clique ou clique do meio | Abre outra janela |
| `Ctrl`+clique | Mostra o programa no Explorador de Arquivos |
| Botão direito num app | Nova janela, arquivos recentes, fixar ou desafixar (neste ambiente ou em todos), mostrar no Explorador, fechar janelas, encerrar processo |
| `Ctrl+Shift`+clique num programa | Abre como administrador |
| Botão direito no vidro, **Abrir os programas deste ambiente** | Abre um por um e pula o que já está aberto |
| Botão direito num programa, nas configurações | Renomeia, troca o ícone ou volta ao original |
| Botão direito num programa fixado, **Separador depois deste** | Divide os programas fixados em grupos; botão direito na linha para remover |
| Arrastar um ícone para o lado | Muda de lugar; arraste para cima e solte para tirar da dock (com **Desfazer**) |
| Parar o ponteiro num app aberto | Prévia ao vivo das janelas |
| Rolar a roda | Ambiente anterior ou próximo |
| Botão direito no vidro | Ambientes, substituir a barra, ocultar automaticamente, janelas seguem, iniciar com o Windows, configurações, sair |
| Soltar arquivos num app | Abre com aquele app |
| Soltar arquivos numa pasta fixada | Move para ela (copia com `Ctrl` ou de outro disco, `Shift` força mover) |
| Soltar arquivos ou programas no vidro | Fixa no ambiente atual |
| Arrastar um site do navegador para a dock | Fixa o site no ambiente atual, com o ícone do site |

## Ambientes

Ambientes iniciais são instalados na primeira execução: **Work** (seg-sex 09:00-18:00), **Games** (seg-sex 18:00-09:00), **Study** (manual) e **Weekend** (sáb-dom); renomeie como quiser. Programas que não estão instalados na sua máquina ficam de fora.

O WinDock copia os ajustes e os ambientes uma vez por dia para `%APPDATA%\WinDock\backups` e guarda os últimos 14 dias. Se um arquivo estragar, a cópia boa mais nova volta sozinha. Para voltar a um dia anterior, use **Cópias automáticas** nas configurações do dock.

Os ambientes ficam em `%APPDATA%\WinDock\presets` como JSON, e as configurações editam por você:

```json
{
  "id": "jogos",
  "name": "Jogos",
  "glyph": "🎮",
  "accent": "#7C5CFF",
  "schedule": [
    { "days": "Mon-Fri", "start": "18:00", "end": "24:00" },
    { "days": "Mon-Fri", "start": "00:00", "end": "09:00" }
  ],
  "items": [
    { "name": "Steam", "target": "%ProgramData%\\Microsoft\\Windows\\Start Menu\\Programs\\Steam\\Steam.lnk" },
    { "name": "Downloads", "target": "%USERPROFILE%\\Downloads" }
  ],
  "widgets": [
    { "kind": "clock" },
    { "kind": "timer", "minutes": 10 },
    { "kind": "countdown", "date": "12-25", "label": "o Natal" }
  ]
}
```

`days` aceita `Mon-Fri`, `Sat,Sun`, `Fri-Mon`. O `end` é exclusivo e `24:00` é meia-noite. Vale o primeiro ambiente (pelo nome do arquivo) que combinar com o horário. `target` é um `.exe`, `.lnk` ou pasta (variáveis de ambiente funcionam). Apps da Loja e jogos são salvos como um launcher (`target` mais `args`, `icon` e um `appId`), por exemplo `steam://rungameid/1243130`. Tipos de widget: `clock`, `worldclock`, `weather` (`label` é a cidade), `music`, `claude`, `pomodoro`, `stopwatch`, `timer`, `countdown`, `progress`, `activity`, `network`, `battery`, `disk` (`text` é a unidade, como `C:\`), `peripherals`, `mic`, `note` (`text` é a nota), `todo` (`text` guarda uma tarefa por linha, com `[x] ` na frente das concluídas), `water`, `currency`, `rigdeck` (`text` guarda os atalhos em JSON, feitos no painel), `steam` (`text` com `all` lista também os jogos não instalados), `epic`, `gog`, `ea`, `ubisoft`, `battlenet`, `uninstall`, `convert`, `shelf`, `cleanup`, `colorpicker`, `snippets`, `clipboard`, `units`, `calc`, `password`, `qrcode`, `reminders`, `habits`, `shots`, `usage` e `awake`. `size` é `square` ou `wide` (a música aceita também `full` e `backdrop`); sem ele, vale o padrão. A `date` da contagem é `yyyy-MM-dd` para um dia fixo ou `MM-dd` para repetir todo ano.

### O modo antigo da taskbar

Antes do dock, o WinDock trocava os apps fixados na barra de tarefas de verdade. Isso continua funcionando: ligue **Também trocar os fixados da barra do Windows** na aba **Dock**. Cada troca então regrava o armazenamento de apps fixados (a chave de registro `Taskband` e os atalhos de `User Pinned\TaskBar`) e reinicia o `explorer.exe` por trás de uma imagem da barra. **Restaurar barra original** traz de volta os fixados que você tinha antes do WinDock mexer.

## FAQ

**Ele substitui a barra de tarefas?** Só se você ligar. Por padrão o dock fica acima da barra. Com **Substituir a barra de tarefas do Windows** ligado, a barra some e o dock traz Iniciar, relógio e configurações rápidas. O botão `^` mostra a barra de verdade para os ícones da bandeja. Feche o WinDock e a barra volta exatamente como estava, mesmo depois de um travamento.

**O que o processo vigia faz?** Quando o WinDock esconde a barra ou uma janela, ele abre uma cópia mínima de si mesmo (`WinDock.exe --watchdog`) que só espera. Se o WinDock fechar por qualquer motivo, o vigia mostra de novo a barra e todas as janelas escondidas. Se os dois forem encerrados à força, a próxima abertura do WinDock arruma tudo.

**O widget de uso do Claude lê minhas conversas?** Não. Ele lê só as duas porcentagens de uso e os horários de renovação, no mesmo endereço da Anthropic que o Claude Code usa, com o login que o Claude Code já guarda neste PC. O WinDock consulta no máximo a cada cinco minutos. O Claude Code só renova esse login enquanto está aberto, então quando ele expira (depois de uma noite com o PC desligado) o WinDock renova do mesmo jeito que o Claude Code e grava o novo no mesmo arquivo, e o Claude Code continua funcionando. O login não vai para lugar nenhum além da Anthropic (api.anthropic.com e platform.claude.com).

**O que o widget de clima envia?** Só a cidade que você digitou, para o Open-Meteo (grátis, sem conta), e depois as coordenadas dela para buscar a previsão, a cada 10 minutos enquanto o widget está no dock (bem abaixo do limite grátis de 10.000 chamadas por dia). Com a cidade vazia ele pede a localização ao Windows, o que só funciona se apps da área de trabalho puderem usá-la nas configurações de privacidade do Windows.

**O que o calendário lê?** Só o endereço que você colar, para ler os eventos a cada 15 minutos, e só com o widget no dock. O endereço fica neste PC, no arquivo do ambiente, e não vai junto quando o ambiente é exportado.

**O que acontece quando fixo um site?** O WinDock abre a página dele uma vez para pegar o ícone, direto no site, sem serviço de terceiros e sem cookies, e guarda no PC.

**Ambientes são áreas de trabalho virtuais?** Não, eles funcionam na área de trabalho em que você está. Com **Janelas seguem o ambiente** ligado, as janelas dos outros ambientes ficam escondidas e voltam quando você volta. Janelas que rodam como administrador (como o Gerenciador de Tarefas) não podem ser escondidas por um app comum e ficam onde estão.

**Por que o dock sumiu enquanto eu jogava?** O WinDock sai da frente quando a janela da frente cobre a tela inteira, como um jogo ou vídeo em tela cheia.

**O contador de não lidas lê minhas mensagens?** Não. O Windows guarda o número que cada app põe no ícone da barra no banco de notificações; o WinDock lê só esses números, sem alterar nada, e nunca o texto de uma notificação.

**Ele procura atualizações?** A cada poucas horas ele pergunta ao GitHub (api.github.com) qual é a última versão, e só isso. Uma versão nova aparece no menu da bandeja e na aba **Dock** com um link para baixar; nada é baixado nem instalado sozinho. Desligue em **Avisar quando sair versão nova**.

**Ele deixa o PC lento?** Parado, ele usa uns 0,2% de um núcleo do processador e uns 230 MB de memória privada, a maior parte do runtime .NET que vem dentro do exe único (medido no Windows 11, veja `TODO PERFORMANCE.md`). Ele ouve os eventos de janelas do Windows em vez de ficar consultando.

**Quais programas ele fixa?** Qualquer `.exe`, `.lnk` ou pasta, apps da Microsoft Store e jogos instalados da Steam, Epic, GOG, EA, Ubisoft e Battle.net. Um jogo aberto acende o ícone fixado dele.

**Funciona no Windows 10?** Não usa nenhuma API exclusiva do Windows 11, mas só foi testado no Windows 11. Relatos do Windows 10 são bem-vindos.

**É seguro? Por que o Windows avisa?** O código está todo neste repositório. O aviso é o Windows sendo cauteloso com um arquivo sem assinatura. O WinDock mexe só nas configurações do seu próprio usuário: a visibilidade e o ocultar automático da barra enquanto a substitui e, no modo antigo da taskbar, os apps fixados.

## Compilar

Precisa do [.NET 10 SDK](https://dotnet.microsoft.com/download) no Windows.

```powershell
dotnet run --project src/WinDock
dotnet test
dotnet publish src/WinDock -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

`WinDock.exe --exit` fecha um WinDock aberto de forma limpa, útil antes de recompilar. Defina `WINDOCK_HOME` para guardar as configurações em outra pasta. Estrutura: `Models/` (ambientes, agenda, configurações), `Services/` (rastreio de janelas, barra e processo vigia, lançadores, fixados da taskbar, bandeja), `ViewModels/` (tiles do dock, widgets, MVVM Toolkit), `Views/` (janela do dock, painel da lente, prévias, pilhas de pastas, configurações) e `Themes/` (XAML).

## Licença

[MIT](LICENSE). As fontes incluídas (Michroma, Space Mono) estão sob a SIL Open Font License.
