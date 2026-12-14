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

Abra os PRs para `Developer` e promova para `main` depois de testar. Um push em `main` dispara o workflow **Windows game** no GitHub Actions. Quando o projeto Unity muda, o runner gera o executável Windows x64. O publicador usa a ferramenta compartilhada de empacotamento do repositório do launcher para assinar o manifesto, verificar os blocos enviados e publicar a release do jogo.

O `bundleVersion` da Unity indica a versão do jogo. Se os arquivos do jogo mudarem e esse número continuar igual, a publicação incrementa o patch. Para escrever notas de uma versão do jogo, atualize `patch-notes/current.json` com listas em `pt-BR` e `en` no mesmo PR.

## 📖 Sobre o projeto

**The Last Teacher** transforma o cotidiano escolar em um jogo de luta 2D. O projeto reúne programação, game design e arte em pixel art para criar uma experiência de combate inspirada na comunidade escolar.
