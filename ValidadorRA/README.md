<!--
  @project Validador RA (Validador de ROMs para RetroAchievements)
  @module Documentação
  @author amaro-netto / Amaro Amarante da Silva Netto
  @company CTRL+3 · ctrl3.com.br (desenvolvedor da empresa)
  @contact contato@amaronetto.com.br
  @date 01/12/2026
  Ficam resguardados os direitos morais do autor original, sendo vedada a
  remoção deste aviso de autoria (Lei 9.609/1998).
-->

# Validador RA — Validador de ROMs para RetroAchievements

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-12-239120?style=for-the-badge&logo=csharp&logoColor=white)
![C++](https://img.shields.io/badge/C++-11-00599C?style=for-the-badge&logo=cplusplus&logoColor=white)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?style=for-the-badge&logo=windows&logoColor=white)
![RetroAchievements](https://img.shields.io/badge/rcheevos-hash-FFB000?style=for-the-badge)
![Licença](https://img.shields.io/badge/Licen%C3%A7a-GPL--3.0-blue?style=for-the-badge)
![Status](https://img.shields.io/badge/Status-Em%20Desenvolvimento-yellow?style=for-the-badge)

<p>&nbsp;</p>

<div align="center">
  <img src="src/ValidadorRA/assets/app-icon.svg" alt="Ícone do Validador RA" width="110">
  <h3>Descubra em lote quais ROMs e ISOs da sua coleção são reconhecidas pelo RetroAchievements, com um único .exe.</h3>
</div>

<p>&nbsp;</p>

### **Índice**

1. 📝 [Descrição do Projeto](#-descrição-do-projeto)
2. ⚙️ [Arquitetura e Tecnologias](#️-arquitetura-e-tecnologias)
3. 📁 [Estrutura do Projeto](#-estrutura-do-projeto)
4. 🔄 [Fluxo de Funcionamento](#-fluxo-de-funcionamento)
5. 🚀 [Funcionalidades](#-funcionalidades)
6. 📡 [Integração com o RetroAchievements](#-integração-com-o-retroachievements)
7. 💻 [Como Executar o Projeto](#-como-executar-o-projeto)
8. 🔒 [Segurança e Privacidade](#-segurança-e-privacidade)
9. 🛠️ [Solução de Problemas](#️-solução-de-problemas)
10. 🧭 [Próximos Passos](#-próximos-passos)
11. 👥 [Equipe do Projeto](#-equipe-do-projeto)
12. ✅ [Conclusão](#-conclusão)
13. 📸 [Prévia do Projeto](#-prévia-do-projeto)
14. 🔏 [Assinatura de Código e Distribuição](#-assinatura-de-código-e-distribuição)
15. ⚖️ [Autoria e Direitos de Uso](#️-autoria-e-direitos-de-uso)

<p>&nbsp;</p>

## 📝 **Descrição do Projeto**

O **Validador RA** é um aplicativo para Windows que gera o **hash oficial do RetroAchievements** de cada ROM ou ISO e consulta no site se aquele arquivo é reconhecido (tem conquistas). Ele substitui o antigo `ValidadorRA.ps1` + `Abrir_Validador.bat` + `RAHasher.exe`: agora é **um único `ValidadorRA.exe`**, sem instalar nada.

O cálculo do hash usa a mesma biblioteca dos emuladores, o **rcheevos**, compilada a partir deste repositório (fork do RALibretro) numa DLL embutida no executável. Por isso o resultado é idêntico ao do `RAHasher`, inclusive para `.chd`, `.cue`, `.iso` e `.zip`. A consulta online roda em paralelo enquanto o próximo arquivo é processado, e tudo pode ser feito **offline** num PC sem internet e validado depois via CSV.

### **Principais Diferenciais**

* 📦 **Um único .exe:** a biblioteca de hash e o runtime .NET vão dentro do executável.
* 🎯 **Hash idêntico ao RAHasher:** mesmo código do rcheevos, com suporte a CHD (incluindo CHD com pai).
* 🔍 **Detecção automática de console:** tenta todos os consoles compatíveis com a extensão.
* ⚡ **Sem travar a janela:** hash numa fila e consultas simultâneas ao RetroAchievements (1 a 6).
* 💾 **Cache inteligente:** arquivos já calculados e hashes já consultados não são refeitos.
* 🔌 **Modo offline + CSV:** gera os hashes sem internet e valida o relatório em outra máquina.
* 🧾 **Compatível com o script antigo:** importa os CSVs gerados pelo `ValidadorRA.ps1`.

<p>&nbsp;</p>

## ⚙️ **Arquitetura e Tecnologias**

```mermaid
graph LR
  subgraph App["ValidadorRA.exe (.NET 8 WinForms)"]
    UI[MainForm] --> V[Validador]
    V --> HS[HashService]
    V --> RA[RetroAchievementsClient]
    HS --> C[(cache.json)]
    V --> CSV[CsvReport]
  end
  subgraph Nativo["rahash.dll (C/C++)"]
    API[rahash_api] --> RC[rcheevos rc_hash]
    API --> CHD[HashCHD + libchdr]
  end
  HS -- P/Invoke --> API
  RA -- HTTPS --> SITE[(retroachievements.org)]
```

#### **Tecnologias Utilizadas**

| Camada | Tecnologia | Função |
| :--- | :--- | :--- |
| Interface | .NET 8 + Windows Forms | Janela, arrastar e soltar, tabela, filtros |
| Núcleo | C# 12 | Fila de hash, consultas, cache e CSV |
| Hash | rcheevos (MIT) | Algoritmos oficiais de identificação do RetroAchievements |
| Discos CHD | libchdr + `src/HashCHD.cpp` | Leitura de imagens `.chd` |
| Ponte nativa | `ValidadorRA/native/rahash_api.cpp` | API C exportada pela `rahash.dll` |
| Build nativo | MinGW-w64 + `make` | Gera a `rahash.dll` (estática, sem dependências) |
| Publicação | `dotnet publish` single-file | Um `.exe` x64 auto-contido e comprimido |
| Banco local | SQLite (Microsoft.Data.Sqlite) | Biblioteca: catálogo, ROMs varridas e histórico |
| Compactados | SharpCompress (MIT) | Leitura de `.7z` e `.zip` |
| CI | GitHub Actions | Compila, assina (SignPath) e publica o `.exe`; gera o `.msix` da Loja |

<p>&nbsp;</p>

## 📁 **Estrutura do Projeto**

```bash
ValidadorRA/
├── README.md                     # 📘 este documento
├── AUTHORS.md                    # ⚖️ autoria e créditos
├── PRIVACIDADE.md                # 🔒 política de privacidade (também para a Loja)
├── msix/
│   ├── AppxManifest.xml          # 🏪 manifesto do pacote da Microsoft Store
│   └── Assets/                   # 🖼️ logos do pacote
├── native/
│   ├── Makefile                  # 🛠️ build da rahash.dll (TARGET=win64) e da .so de teste
│   ├── rahash_api.h              # 🔌 API C exportada
│   └── rahash_api.cpp            # 🧮 hash por arquivo/memória com rcheevos + CHD
└── src/ValidadorRA/
    ├── ValidadorRA.csproj        # 📦 publicação em arquivo único
    ├── Program.cs                # 🚪 ponto de entrada (janela ou linha de comando) e log de erros
    ├── Cli/
    │   └── LinhaDeComando.cs     # ⌨️ modo linha de comando (--pasta, --csv, --biblioteca)
    ├── assets/                   # 🎨 ícone do app e logo do autor
    ├── Core/
    │   ├── Consoles.cs           # 🎮 consoles (IDs do rcheevos) e extensões
    │   ├── NativeHasher.cs       # 🔗 P/Invoke da rahash.dll
    │   ├── HashService.cs        # 🧮 hash com .zip/.7z e cache
    │   ├── IconeService.cs       # 🖼️ ícones dos jogos (baixa uma vez)
    │   ├── RomScanner.cs         # 📂 varredura (ignora trilhas de .cue/.gdi/.m3u)
    │   ├── RetroAchievementsClient.cs # 🌐 consultas HTTPS com novas tentativas
    │   ├── Validador.cs          # ⚙️ orquestra fila de hash + consultas paralelas
    │   ├── CsvReport.cs          # 🧾 exporta/importa CSV (compatível com o .ps1)
    │   ├── RomResult.cs          # 📄 modelo de resultado
    │   ├── AppData.cs            # 💾 configurações, cache e chave cifrada (DPAPI)
    │   └── Biblioteca/
    │       ├── BancoDados.cs     # 🗄️ SQLite local: catálogo, ROMs varridas e histórico
    │       ├── PastasBatocera.cs # 🗂️ pasta do Batocera (nes, psx, ps2...) → console
    │       ├── Classificador.cs  # 🏷️ correto, hash errado, sem conquistas, não existe
    │       ├── BibliotecaService.cs # 🔁 varredura incremental e atualização do catálogo
    │       └── RelatorioBiblioteca.cs # 🧾 relatório HTML e CSV
    └── UI/
        ├── Theme.cs              # 🎨 identidade visual CTRL+3
        ├── MainForm.cs           # 🖥️ janela principal
        ├── BibliotecaForm.cs     # 📚 biblioteca do Batocera
        ├── IconesUi.cs           # 🖼️ ícones nas tabelas
        ├── SettingsForm.cs       # ⚙️ configurações
        └── AboutForm.cs          # 👤 sobre, autoria e licença
.github/workflows/validador-ra.yml # 🤖 build do .exe e Release por tag
```

<p>&nbsp;</p>

## 🔄 **Fluxo de Funcionamento**

```mermaid
sequenceDiagram
  participant U as Usuário
  participant App as Validador RA
  participant DLL as rahash.dll
  participant RA as retroachievements.org
  U->>App: Arrasta pasta/ROMs
  App->>App: Varre arquivos (ignora .bin de .cue)
  loop um arquivo por vez
    App->>DLL: rahash_hash_file(console, caminho)
    DLL-->>App: hash(es) MD5
    App-)RA: dorequest.php?r=gameid&m=hash (em paralelo)
    RA--)App: GameID (0 = incompatível)
  end
  App-->>U: Tabela com status, Game ID e hash
```

### **Detalhamento**

1. **Varredura:** junta os arquivos das pastas (com ou sem subpastas) e descarta os que já são referenciados por `.cue`, `.gdi`, `.ccd` ou `.m3u`, evitando duplicatas.
2. **Hash:** cada arquivo vai para a `rahash.dll`. Em `.zip` e `.7z`, a ROM é lida na memória; discos grandes e conjuntos `.cue` + `.bin` vão para uma pasta temporária que é apagada no final (Arcade usa o arquivo compactado inteiro). Com "Detectar automaticamente", todos os consoles possíveis são tentados.
3. **Consulta:** cada hash é enviado ao RetroAchievements. Se um arquivo gerar mais de um hash possível, vale o primeiro reconhecido.
4. **Resultado:** **COMPATÍVEL** (tem Game ID), **INCOMPATÍVEL** (hash desconhecido), **SEM REDE** (hash ok, consulta falhou), **HASH OK (OFFLINE)** ou **ERRO**.
5. **Relatório:** exporta CSV com `Status;Arquivo;GameID;Hash;Console;Titulo;Caminho;Conquistas`.

<p>&nbsp;</p>

## 🚀 **Funcionalidades**

### **1. 🎮 Verificação**
* Arquivos soltos, pastas inteiras (com subpastas) ou arrastar e soltar.
* Soltar uma pasta sobre o ícone do `.exe` já inicia a verificação.
* 45 consoles na lista, com detecção automática.
* `.zip` e `.7z` suportados, inclusive `.cue` + `.bin` compactados juntos.

### **2. 🌐 Online e offline**
* Consultas simultâneas configuráveis e novas tentativas automáticas.
* Modo offline gera só os hashes; "Validar CSV" consulta depois.
* Com a chave da Web API: **ícone do jogo**, título e **número de conquistas** na tabela. Se a Biblioteca já baixou o catálogo do console, esses dados vêm dele, sem consultar a internet.

### **3. 🧰 Produtividade**
* Filtro por status e busca por nome, hash ou título.
* Copiar hash (um ou vários), abrir a página do jogo, mostrar o arquivo na pasta.
* Botão direito: consultar novamente só os itens selecionados.
* Cache de hashes e de consultas entre execuções.

### **4. 📚 Biblioteca (Batocera)**
* Botão **Biblioteca (Batocera)** na janela principal. Aponte para `\\BATOCERA\share\roms` (padrão) ou para qualquer pasta com a mesma estrutura.
* Varre todas as subpastas e descobre o console pelo nome da pasta do Batocera (`nes`, `snes`, `psx`, `ps2`, `gamecube`, `dreamcast`...). Pastas desconhecidas usam a detecção automática.
* Guarda tudo num banco pequeno (`biblioteca.db`). Na próxima varredura, só calcula o hash de arquivos novos ou alterados, o que deixa a rede do Batocera rápida de novo.
* Baixa o catálogo do RetroAchievements de cada console (todos os jogos, hashes aceitos e número de conquistas) e atualiza a cada 7 dias, ou na hora pelo botão **Atualizar catálogo agora**.
* Cada ROM recebe uma situação:

| Situação | Significado |
| :--- | :--- |
| **CORRETO** | O hash bate e o jogo tem conquistas |
| **HASH ERRADO** | O jogo tem conquistas (achado pelo nome do arquivo), mas o seu dump não é aceito. O painel mostra os arquivos e MD5 corretos |
| **SEM CONQUISTAS** | O jogo existe no RA, mas ainda não tem conquistas |
| **NÃO EXISTE NO RA** | Nenhum jogo com esse hash ou nome no console |

* **Mudanças recentes:** mostra o que mudou desde a última varredura (ROM nova, removida, jogo que ganhou conquistas, dump corrigido).
* Relatório em **HTML** (página única, abre em qualquer navegador) e **CSV**, com os hashes aceitos para cada ROM errada.

### **5. ⌨️ Linha de comando**

Com qualquer opção começando por `--`, o programa roda sem abrir a janela (bom para `.bat`, PowerShell e Agendador de Tarefas).

```bash
# validar uma pasta e salvar o CSV
ValidadorRA.exe --pasta "D:\ROMs\PS2" --console PS2 --subpastas --csv relatorio.csv

# só gerar os hashes (sem internet)
ValidadorRA.exe --pasta "D:\ROMs" --offline --csv hashes.csv

# biblioteca do Batocera com relatório HTML
ValidadorRA.exe --biblioteca "\\BATOCERA\share\roms" --html biblioteca.html --csv biblioteca.csv

# todas as opções
ValidadorRA.exe --ajuda
```

| Código de saída | Significado |
| :---: | :--- |
| `0` | Tudo certo |
| `1` | Terminou, mas há ROMs incompatíveis, com hash errado ou com erro |
| `2` | Parâmetros inválidos |
| `3` | Falha inesperada |
| `130` | Cancelado (Ctrl+C) |

* A saída padrão tem uma linha por arquivo, separada por tabulação; progresso e resumo vão para a saída de erro.
* O `.exe` é um programa de janela. Para o Prompt de Comando esperar o fim, use `start "" /b /wait ValidadorRA.exe ...`. No PowerShell, termine com `| Out-Host`.
* Em agendamentos, a chave da Web API pode vir da variável `VALIDADORRA_CHAVE_API`.
* Instalado pela Microsoft Store, o comando `ValidadorRA` fica disponível direto no terminal.

<p>&nbsp;</p>

## 📡 **Integração com o RetroAchievements**

| Recurso | Interface | Uso no sistema |
| :--- | :--- | :--- |
| Identificação do jogo | `GET /dorequest.php?r=gameid&m=<md5>` | Descobre o Game ID do hash (sem login) |
| Dados do jogo | `GET /API/API_GetGameExtended.php?i=<id>&f=3&y=<chave>` | Título, número de conquistas e ícone (opcional) |
| Ícone do jogo | `GET https://media.retroachievements.org/Images/<id>.png` | Ícone na tabela (guardado na pasta `icones`) |
| Catálogo do console | `GET /API/API_GetGameList.php?i=<console>&h=1&f=0&y=<chave>` | Biblioteca: todos os jogos, hashes e conquistas (guardado por 7 dias) |
| Arquivos aceitos | `GET /API/API_GetGameHashes.php?i=<id>&y=<chave>` | Biblioteca: nome e MD5 dos dumps aceitos (guardado por 30 dias) |
| Página do jogo | `https://retroachievements.org/game/<id>` | Botão "Abrir página do jogo" |

### **Requisitos**

* Internet com HTTPS para `retroachievements.org` (o proxy do sistema é respeitado).
* Opcional na verificação comum, **obrigatória na Biblioteca**: a **chave da Web API** da sua conta (retroachievements.org > Configurações).

<p>&nbsp;</p>

## 💻 **Como Executar o Projeto**

### **Pré-requisitos**

* **Para usar:** Windows 10 ou 11 de 64 bits. Nada mais.
* **Para compilar:** .NET SDK 8, `make` e MinGW-w64 (MSYS2 no Windows ou `mingw-w64` no Linux).

### **Instalação**

```bash
# Opção 1 (recomendada): instale pela Microsoft Store, sem nenhum aviso do Windows
# Opção 2: baixe o ValidadorRA.exe em Releases (assinado digitalmente), coloque em qualquer pasta e dê dois cliques
# Depois: arraste uma pasta de ROMs para a janela e a tabela começa a se preencher
```

Para compilar a partir do código:

```bash
# 1. Submódulos usados pelo hash
git submodule update --init --depth 1 src/rcheevos src/libchdr

# 2. Biblioteca nativa (gera ValidadorRA/native/build/win64/rahash.dll)
make -C ValidadorRA/native TARGET=win64

# 3. Executável único (gera ValidadorRA/publish/ValidadorRA.exe)
dotnet publish ValidadorRA/src/ValidadorRA/ValidadorRA.csproj -c Release -o ValidadorRA/publish
```

### **Comandos do Dia a Dia**

| Comando | O que faz |
| :--- | :--- |
| `make -C ValidadorRA/native TARGET=win64` | Compila a `rahash.dll` para Windows |
| `make -C ValidadorRA/native` | Compila a `librahash.so` para testes no Linux |
| `make -C ValidadorRA/native clean` | Apaga os objetos compilados |
| `dotnet publish ValidadorRA/src/ValidadorRA -c Release -o ValidadorRA/publish` | Gera o `.exe` único |
| `git tag validador-v1.2.0 && git push origin validador-v1.2.0` | Publica uma Release com o `.exe` (assinado, se a SignPath estiver configurada) e gera o `.msix` da Loja |

### **Variáveis de Ambiente**

| Variável | Descrição | Obrigatória |
| :--- | :--- | :---: |
| `VALIDADORRA_API_BASE` | Endereço alternativo da API (só para testes com servidor simulado) | — |
| `VALIDADORRA_CHAVE_API` | Chave da Web API (substitui a salva em Configurações; útil em agendamentos) | — |

### **Modo portátil**

Crie um arquivo vazio `portable.txt` ao lado do `ValidadorRA.exe`: configurações e cache passam a ficar na pasta `dados\` junto do programa (bom para pendrive). Sem ele, ficam em `%LOCALAPPDATA%\CTRL3\ValidadorRA`.

<p>&nbsp;</p>

## 🔒 **Segurança e Privacidade**

| Aspecto | Implementação |
| :--- | :--- |
| Dados enviados | Só o hash MD5 de cada arquivo (e a chave da Web API, se configurada) para `retroachievements.org` |
| Arquivos | Nenhuma ROM é enviada ou alterada; leitura somente |
| Chave da Web API | Guardada cifrada com DPAPI (só o seu usuário do Windows consegue ler) |
| Política de privacidade | [PRIVACIDADE.md](PRIVACIDADE.md) (também usada na página da Microsoft Store) |
| Conexão | HTTPS, identificação `ValidadorRA/<versão>` no User-Agent |
| Erros | Registrados localmente em `erros.log` na pasta de dados |
| Biblioteca | `biblioteca.db` (SQLite) fica só no seu computador, na pasta de dados; o Batocera só é lido |

<p>&nbsp;</p>

## 🛠️ **Solução de Problemas**

| Sintoma | Causa provável | O que fazer |
| :--- | :--- | :--- |
| "rahash.dll não encontrada" | `.exe` compilado sem a DLL | Baixe o `.exe` da Release ou rode o passo 2 da compilação antes |
| Tudo "SEM REDE (HASH OK)" | Firewall/proxy bloqueando | Passe o mouse no status para ver o erro; exporte o CSV e valide em outra rede |
| "INCOMPATÍVEL" num jogo conhecido | Dump diferente do aceito pelo RA | Compare o hash na página "Supported Game Files" do jogo |
| "Formato não reconhecido" | Console errado ou extensão não suportada | Use "Detectar automaticamente" ou escolha o console certo |
| `.chd` com acento no caminho falha | libchdr só abre caminhos ANSI | Renomeie a pasta sem acentos (o app tenta o nome curto 8.3 antes) |
| `.7z` dá erro | Arquivo corrompido ou protegido por senha | Teste o arquivo no 7-Zip; arquivos com senha não são suportados |
| "O Windows protegeu o computador" | `.exe` sem assinatura (versões antigas ou compiladas por você) | Instale pela Microsoft Store ou baixe o `.exe` assinado da Release. Se quiser rodar mesmo assim: "Mais informações" > "Executar assim mesmo" |
| Linha de comando não mostra nada | O `.exe` é de janela e o terminal não esperou | Use `start "" /b /wait ValidadorRA.exe ...` ou, no PowerShell, `... | Out-Host` |
| `\\BATOCERA` não abre | Batocera desligado, rede diferente ou nome não resolvido | Use o IP: `\\192.168.x.x\share\roms` (o IP aparece em Menu > Configurações de rede no Batocera) |
| Tudo "SEM CATÁLOGO" na Biblioteca | Chave da Web API ausente ou recusada | Configure a chave em Configurações e clique em "Atualizar catálogo agora" |
| ROM "HASH ERRADO" sem arquivos aceitos listados | Lista de dumps ainda não baixada | Selecione a linha com internet: o painel busca os arquivos aceitos |

<p>&nbsp;</p>

## 🧭 **Próximos Passos**

- [x] Modo linha de comando (`ValidadorRA.exe --pasta ... --csv ...`) para automação
- [x] Ícone do jogo e número de conquistas na tabela (via Web API)
- [x] Suporte a `.7z`
- [x] Assinatura digital do executável (SignPath Foundation) e pacote para a Microsoft Store
- [ ] Ícones também no relatório HTML da Biblioteca
- [ ] Versão em inglês

<p>&nbsp;</p>

## 👥 **Equipe do Projeto**

<a href="https://github.com/amaro-netto" title="Amaro Netto">
  <img width="180" src="https://github.com/user-attachments/assets/b7a3a1bf-304a-4974-b75f-1d620ad6ecf1" alt="Amaro Netto Soluções"/>
</a>

<p>&nbsp;</p>

## ✅ **Conclusão**

O projeto nasceu de um script PowerShell que chamava o `RAHasher.exe` para validar coleções de jogos. O script funcionava, mas dependia de três arquivos soltos, travava a janela durante o hash e passava siglas de console que algumas versões do RAHasher não aceitam.

O Validador RA leva o mesmo objetivo para um aplicativo de verdade: o hash vem direto do rcheevos dentro do próprio `.exe`, a interface continua respondendo, e o modo offline com CSV continua funcionando como antes.

> [!IMPORTANT]
> Este programa não é oficial do RetroAchievements. Use apenas com cópias de jogos que você tem o direito de possuir. A consulta usa a API pública do site: evite rodar milhares de arquivos de uma vez com muitas consultas simultâneas.

<p>&nbsp;</p>

## 📸 **Prévia do Projeto**

<!-- Para exibir a prévia: salve uma captura da janela em ValidadorRA/docs/img/validador-ra.png e troque este comentário pela tabela abaixo.
| Janela principal |
| :---: |
| ![Janela principal do Validador RA](docs/img/validador-ra.png) |
-->
<img width="1765" height="1153" alt="Captura de tela 2026-12-01 134357" src="https://github.com/user-attachments/assets/f4074883-cabd-44df-97fd-b659683d61bf" />


<p>&nbsp;</p>

## 🔏 **Assinatura de Código e Distribuição**

| Canal | Como é assinado |
| :--- | :--- |
| Microsoft Store | Pacote MSIX gerado pelo workflow e assinado pela própria Microsoft na publicação |
| Releases do GitHub | `.exe` assinado no GitHub Actions |

**Política de assinatura de código:** assinatura de código gratuita fornecida pela [SignPath.io](https://about.signpath.io), certificado emitido pela [SignPath Foundation](https://signpath.org).

| Papel | Responsável |
| :--- | :--- |
| Autor, revisor e aprovador das assinaturas | [Amaro Netto (amaro-netto)](https://github.com/amaro-netto) |

* Só são assinados binários gerados pelo workflow `validador-ra.yml` a partir do código deste repositório, em tags `validador-v*`.
* O programa não coleta dados pessoais; veja a [política de privacidade](PRIVACIDADE.md).

<p>&nbsp;</p>

## ⚖️ **Autoria e Direitos de Uso**

Este aplicativo foi arquitetado e desenvolvido por Amaro Netto como produto da **CTRL+3**, dentro de um fork do RALibretro.

- **Desenvolvimento e Arquitetura:** Amaro Amarante da Silva Netto / [amaro-netto](https://github.com/amaro-netto)
- **Empresa:** CTRL+3 · [ctrl3.com.br](https://ctrl3.com.br) · contato@ctrl3.com.br
- **Contato:** contato@amaronetto.com.br · [amaronetto.com.br](https://amaronetto.com.br)
- **Stack Tecnológica:** .NET 8 (C#, Windows Forms), C/C++ (rcheevos, libchdr), MinGW-w64 e GitHub Actions.
- **Licenciamento:** distribuído sob a **GNU GPL v3**, a mesma licença do RALibretro (ver `COPYING` na raiz). O rcheevos é MIT. A autoria intelectual da arquitetura e do código do Validador RA permanece com o desenvolvedor original, conforme a legislação brasileira de direitos autorais de software (Lei 9.609/1998), sendo vedada a remoção dos avisos de autoria.

---

<div align="center">
  <strong>© 2026 Validador RA</strong> - Desenvolvido por <em>Amaro Netto</em> · CTRL+3.
</div>
