<div align="center">

# 🥊 THE LAST TEACHER

### A escola virou arena.

Um jogo de luta 2D em pixel art inspirado no cotidiano escolar. Escolha seu lutador, domine habilidades especiais e descubra quem vence essa batalha!

**Desenvolvido em Unity por estudantes de Desenvolvimento de Sistemas.**

</div>

---

## 🎮 Conheça os lutadores

<table align="center">
  <tr>
    <th>Diego</th>
    <th>Jamanta</th>
    <th>Renata</th>
    <th>Carriero</th>
  </tr>
  <tr>
    <td align="center">
      <img src="docs/previews/diego-idle.gif" width="220" alt="Diego em animação idle">
    </td>
    <td align="center">
      <img src="docs/previews/jamanta-idle.gif" width="220" alt="Jamanta em animação idle">
    </td>
    <td align="center">
      <img src="docs/previews/renata-idle.gif" width="220" alt="Renata em animação idle">
    </td>
    <td align="center">
      <img src="docs/previews/carriero-idle.gif" width="220" alt="Carriero em animação idle">
    </td>
  </tr>
</table>

<div align="center">

**4 LUTADORES · 3 MODOS DE JOGO · ARENAS ESCOLARES · HABILIDADES ESPECIAIS**

</div>

---

## ⚔️ Modos de jogo

- **Jogador vs. CPU:** enfrente a inteligência artificial com três níveis de dificuldade.
- **Jogador vs. Jogador:** desafie outra pessoa em um duelo local.
- **CPU vs. CPU:** acompanhe dois bots disputando uma luta.

## ✨ Destaques

- Quatro personagens com identidade visual e habilidades próprias.
- Sistema de combate com ataques, defesa, energia e golpes especiais.
- Arenas inspiradas em ambientes escolares, como quadra, corredor e pátio.
- Objetos interativos durante os combates.
- Inteligência artificial com diferentes níveis de dificuldade.
- Interface em português e inglês.
- Configurações de áudio, vídeo e controles.

## 🛠️ Tecnologias

- Unity
- C#
- Pixel Art

## 🚀 Como executar o projeto

Para jogar no Windows, baixe o instalador nas [releases do launcher](https://github.com/Caetas123/launcher-the-last-teacher/releases/latest). O launcher instala e mantém o jogo atualizado usando as releases assinadas deste repositório.

1. Instale o Unity Hub.
2. Instale uma versão do Unity compatível com o projeto.
3. Clone este repositório.
4. No Unity Hub, selecione **Add project from disk** e escolha a pasta clonada.
5. Aguarde a importação dos arquivos e a instalação automática dos pacotes.
6. Abra a cena inicial do jogo e execute pelo Editor.

Os arquivos `Packages/manifest.json` e `Packages/packages-lock.json` contêm as dependências necessárias para a instalação dos pacotes do projeto.

## Publicação do jogo

Abra os PRs para `Developer` e promova para `main` depois de testar. O workflow **Windows game** escolhe as etapas pelo conteúdo do PR ou do push.

- Alterações apenas no `README.md` ou em `docs/` ficam fora do workflow. Nesses casos, é esperado que o commit não tenha uma execução na aba **Actions**.
- Alterações nas notas, nos scripts de publicação ou no próprio workflow passam pela validação. As notas escritas pela equipe acompanham a próxima atualização que alterar o projeto Unity.
- Em um push na `main` que alterar `Assets/`, `Packages/` ou `ProjectSettings/`, o GitHub Actions compila o jogo para Windows x64 e publica a release. O publicador usa a ferramenta compartilhada do repositório do launcher para assinar o manifesto e verificar os blocos enviados.

O `bundleVersion` da Unity indica a versão do jogo. Se os arquivos do jogo mudarem e esse número continuar igual, a publicação incrementa o patch.

## Notas do jogo / Game patch notes

### Português (Brasil)

1. Abra [`patch-notes/current.json`](patch-notes/current.json) e substitua as listas pela descrição da próxima versão. Escreva em `pt-BR` e traduza os mesmos itens em `en`.
2. Use uma frase curta para cada mudança e diga o que o jogador vai perceber. Mencione o personagem, a arena ou a tela quando isso ajudar.
3. Inclua o arquivo no PR para `Developer` junto com as mudanças do jogo. Após os testes e a promoção para `main`, a publicação envia as notas para a release do jogo e para a aba **Jogo** do launcher.

O arquivo [`patch-notes/initial.json`](patch-notes/initial.json) guarda as notas da primeira versão. Se o jogo mudar e `current.json` ficar igual, o publicador identifica pelos arquivos alterados quais partes do jogo receberam ajustes.

### English

1. Open [`patch-notes/current.json`](patch-notes/current.json) and replace both lists with notes for the upcoming version. Write the Brazilian Portuguese entries in `pt-BR` and translate the same items into `en`.
2. Use one short sentence per change and describe what players will notice. Name the fighter, arena or screen when it helps.
3. Include the file with the game changes in your PR to `Developer`. After testing and promoting to `main`, publishing sends the notes to the game release and the launcher's **Game** tab.

[`patch-notes/initial.json`](patch-notes/initial.json) contains the notes for the first release. If the game changes and `current.json` stays the same, the publisher uses the changed files to identify which parts of the game were updated.

```json
{
  "pt-BR": [
    "A seleção de personagens agora destaca o lutador escolhido por cada jogador."
  ],
  "en": [
    "The character selection screen now highlights each player's chosen fighter."
  ]
}
```

## 📖 Sobre o projeto

**The Last Teacher** transforma o cotidiano escolar em um jogo de luta 2D. O projeto reúne programação, game design e arte em pixel art para criar uma experiência de combate inspirada na comunidade escolar.
