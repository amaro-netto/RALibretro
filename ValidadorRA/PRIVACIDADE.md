<!--
  @project Validador RA (Validador de ROMs para RetroAchievements)
  @module Política de privacidade (repositório e página da Microsoft Store)
  @author amaro-netto / Amaro Amarante da Silva Netto
  @company CTRL+3 · ctrl3.com.br (desenvolvedor da empresa)
  @contact contato@amaronetto.com.br
  @date 01/12/2026
  Ficam resguardados os direitos morais do autor original, sendo vedada a
  remoção deste aviso de autoria (Lei 9.609/1998).
-->

# Política de Privacidade · Validador RA

*Última atualização: 01/12/2026*

O **Validador RA** é um programa gratuito e de código aberto (GPL-3.0) desenvolvido por **Amaro Netto · CTRL+3**. Esta política explica, em linguagem simples, o que o programa faz com os seus dados, conforme a Lei Geral de Proteção de Dados (Lei 13.709/2018).

## 1. O que o programa NÃO faz

* Não pede cadastro, login nem e-mail.
* Não envia suas ROMs ou ISOs para lugar nenhum: os arquivos são apenas lidos, nunca alterados.
* Não tem anúncios, rastreadores ou estatísticas de uso (analytics).
* Não envia nenhum dado para a CTRL+3 nem para o desenvolvedor.

## 2. O que é enviado ao RetroAchievements

Para saber se uma ROM é compatível, o programa envia ao site **retroachievements.org** (HTTPS):

| Dado | Quando |
| :--- | :--- |
| Hash MD5 de cada arquivo (uma "impressão digital" que não permite reconstruir o arquivo) | Ao validar online |
| Chave da Web API da sua conta RetroAchievements | Só se você configurar, para buscar títulos, conquistas, ícones e o catálogo da Biblioteca |
| Identificação do programa (`ValidadorRA/<versão>`) | Em todas as consultas |

O uso desses dados pelo RetroAchievements segue a política de privacidade do próprio site: https://retroachievements.org/privacy

## 3. O que fica guardado no seu computador

Tudo fica em `%LOCALAPPDATA%\CTRL3\ValidadorRA` (ou na pasta `dados` ao lado do programa, no modo portátil):

| Arquivo | Conteúdo |
| :--- | :--- |
| `config.json` | Preferências e a chave da Web API **cifrada** (DPAPI: só o seu usuário do Windows consegue ler) |
| `cache.json` | Hashes já calculados e respostas do RetroAchievements |
| `biblioteca.db` | Catálogo de jogos do RetroAchievements e a lista de ROMs varridas (caminho, tamanho, hash, situação) |
| `icones\` | Ícones dos jogos baixados do RetroAchievements |
| `erros.log` | Mensagens de erro, para diagnóstico |

Para apagar tudo, desinstale o programa e exclua essa pasta. Nada disso sai do seu computador.

## 4. Pasta de rede do Batocera

Quando você usa a Biblioteca, o programa lê os arquivos da pasta que você escolher (por exemplo `\\BATOCERA\share\roms`). Ele só lê; não grava nada no Batocera.

## 5. Contato

Dúvidas sobre esta política: **contato@amaronetto.com.br** · https://amaronetto.com.br · https://ctrl3.com.br

---

Desenvolvido por **Amaro Netto** · Profissional de TI & Designer · **CTRL+3**
