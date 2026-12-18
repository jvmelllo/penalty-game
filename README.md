# Penalty Shootout

[Apresentação em PDF](Penalty_Shootout_Apresentacao.pdf) · [Jogar no itch.io](https://jvamm.itch.io/penalty-shootout)

Jogo casual 2D de pênaltis feito em Unity, com placar online global (leaderboard). Projeto em grupo do Centro Universitário IBMR, disciplina **Usabilidade, desenvolvimento web, mobile e jogos**.

**Jogue aqui:** https://jvamm.itch.io/penalty-shootout (roda direto no navegador, no computador ou no celular)

## Como jogar

1. Digite seu nome e toque em **JOGAR**.
2. Clique (ou toque) em um ponto do gol para chutar.
3. O goleiro tenta adivinhar o lado. A cada gol ele fica mais difícil.
4. O jogo termina quando o goleiro defende ou o chute vai para fora.
5. Sua **sequência de gols** é enviada automaticamente ao **ranking global**.

O botão **SOM** no canto superior direito liga e desliga o áudio.

## Tecnologias

- **Unity 6000.6.5f1** (template Universal 2D, URP)
- **C#**, com o novo Input System (mouse e toque)
- **dreamlo** (dreamlo.com) como backend do ranking, via requisições HTTP (`UnityWebRequest`)
- Build **WebGL**, publicado no **itch.io**

## Requisitos do trabalho atendidos

| Requisito | Como foi feito |
|---|---|
| Jogo 2D para WebGL/Mobile | Build WebGL, testado no navegador do computador e do celular |
| Controles por clique/toque | Clique ou toque no gol (`PenaltyGame.cs`) |
| Placar online sincronizado | Pontuação enviada ao dreamlo e ranking global exibido no jogo (`DreamloLeaderboard.cs`) |
| Vitória/derrota e envio de pontos | Game Over (defesa ou chute para fora) envia a pontuação automaticamente |
| Build leve e otimizado | Perfil de build **Web - Mobile - Release** e nenhum arquivo de arte ou áudio (imagens e sons são gerados por código) |
| Entrega | Link do itch.io e o código-fonte (este repositório / zip) |

## Estrutura do projeto

```
Assets/
  Scripts/
    PenaltyGame.cs          Lógica do jogo, cenário, goleiro, efeitos, menu, Game Over e telas
    ProceduralArt.cs        Gera por código as imagens: torcida, placas, rede, bola, formas
    SoundSynth.cs           Sintetiza por código os sons: chute, gol, defesa, apito, torcida
    DreamloLeaderboard.cs   Envio de pontuação e leitura do ranking (dreamlo)
    TesteLeaderboard.cs     Script de teste antigo (vazio, sem função)
  Scenes/SampleScene        Cena principal
```

O estádio, a torcida, o campo, o gol, o goleiro, a bola, os efeitos e os sons são criados por código em tempo de execução, sem arquivos de imagem ou de áudio.

## Como rodar o projeto

1. Instale o **Unity Hub** e a versão **6000.6.5f1** do Unity (com o módulo **WebGL Build Support**).
2. Extraia o zip (ou clone `https://github.com/jvmelllo/penalty-game.git`).
3. No Unity Hub, clique em **Add → Add project from disk** e escolha a pasta do projeto.
4. Abra a cena `Assets/Scenes/SampleScene` e aperte **Play**. Na primeira abertura o Unity leva alguns minutos para importar tudo.

### Configuração do ranking (dreamlo)

O objeto **Leaderboard** da cena tem o componente `DreamloLeaderboard`, com os campos **Private Code**, **Public Code** e **Base Url**. Para usar o seu próprio ranking, crie um em dreamlo.com e cole os códigos nesses campos.

> O plano gratuito do dreamlo usa HTTP e guarda as 25 melhores pontuações. Por isso o projeto libera `Allow downloads over HTTP` em Project Settings → Player.

## Gerar o build WebGL

1. **File → Build Profiles**, selecione o perfil **Web - Mobile - Release**.
2. Clique em **Build** e escolha uma subpasta (por exemplo, `Builds`).
3. Compacte o **conteúdo** da pasta em um `.zip`, com o `index.html` na raiz, e envie ao itch.io como projeto HTML.

## Equipe

- João Vitor Mello (GitHub: jvmelllo)
- Theo Fernando
- Vinicius Aragão

## Créditos

- Gráficos: nenhum arquivo de arte externo; todas as imagens são geradas por código (`ProceduralArt.cs`).
- Sons: nenhum arquivo de áudio externo; todos os efeitos são sintetizados por código (`SoundSynth.cs`).
- Ranking online: [dreamlo](https://dreamlo.com)
