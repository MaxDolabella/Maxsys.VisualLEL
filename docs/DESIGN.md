# Design

O que o produto faz e por quê está em `superpowers/specs/2026-12-15-lal-editor-design.md`
(editor) e `superpowers/specs/2026-12-15-lel-intellisense-design.md` (IntelliSense).
Este documento explica **como o código está organizado** para quem vai mantê-lo.

## Estrutura

```
src/Maxsys.VisualLEL.Core/    netstandard2.0, sem dependência do VS nem do WPF
  Model/        Lexicon, Symbol, Description, SymbolType
  Text/         TextNormalizer (ignora maiúsculas e acentos), WordTokenizer (quebra em palavras)
  Linking/      TermIndex + SymbolLocator (acham os links), UnlinkedTerms (links desfeitos),
                ReferenceGraph (quem cita quem)
  Storage/      LexiconSerializer (JSON), LexiconFile (disco)
  Validation/   LexiconValidator e seus tipos
  Editing/      LexiconEditor (criar, apagar, renomear), NavigationHistory (voltar/avançar)
  Export/       HtmlExporter (o léxico como uma página HTML única)
  Naming/       IdentifierNaming (termo do léxico → identificador de C# em cada convenção)
  Completion/   CompletionCatalog (as sugestões), LexiconFolder (acha os .lel de uma pasta),
                CompletionCatalogCache (guarda em memória e observa a pasta)
src/Maxsys.VisualLEL.CodeAnalysis/   netstandard2.0, usa o Roslyn mas nada do VS
  DeclarationKindDetector     "o que está sendo nomeado na posição do cursor?"
  LexiconCompletionProvider   a peça que o IntelliSense do C# consulta
src/Maxsys.VisualLEL/         VSIX, net472
  VisualLelPackage.cs / .vsct / PackageGuids.cs / PackageIds.cs / VSPackage.resx
  Editor/       LexiconEditorFactory e LexiconEditorPane (integração com o VS),
                LexiconEditorControl + view models (tela WPF),
                LinkTextBox + LinkUnderlineAdorner (caixa de texto com links, na edição),
                LinkedTextBlock (texto com links de um clique, na leitura),
                NeighborhoodDiagram + DiagramConnectors (diagrama de quem cita quem)
  Commands/     AddLexiconCommand, ValidateLexiconCommand
  Dialogs/      NameDialog
  Services/     ErrorListReporter, SolutionExplorerSelection
src/Maxsys.VisualLEL.Server/  net8.0, programa de console que entrega o Core ao VS Code
  Program.cs          laço: um pedido JSON por linha na entrada, uma resposta por linha na saída
  RequestHandler      os pedidos (open, edit, countCitations, exportHtml, createEmpty, complete)
  LexiconAnalysis     o que a tela mostra: links de cada texto, vizinhos e problemas
  CompletionRequest   sugestões para o C# (detector + catálogo, os mesmos do VS)
vscode/                       extensão do VS Code (TypeScript)
  src/extension.ts              liga tudo: editor, comandos, sugestões no C#
  src/serverClient.ts           inicia o Server e troca as linhas de JSON com ele
  src/lexiconEditorProvider.ts  uma sessão por .lel aberto: documento, tela e servidor
  media/editor.js + editor.css  a tela (webview), em JavaScript puro
tests/Maxsys.VisualLEL.Core.Tests/           xunit, net8.0
tests/Maxsys.VisualLEL.CodeAnalysis.Tests/   xunit, net8.0
tests/Maxsys.VisualLEL.Server.Tests/         xunit, net8.0
```

## Por que o Core é separado

A tentativa de 2017 morreu com a lógica presa dentro do designer: não dava para testar sem
abrir o Visual Studio, então ninguém conseguia consertar. Aqui a regra é: **tudo que dá
para decidir sem o VS vai no Core e tem teste**. O VSIX só pergunta ao Core e desenha a
resposta.

Na prática: se um link aparece errado, o bug está no `SymbolLocator` e se reproduz com um
teste de uma linha em `SymbolLocatorTests`. Não é preciso abrir o VS para investigar.

## Como os links são achados

1. `WordTokenizer` quebra o texto em palavras, guardando a posição de cada uma **no texto
   original** e uma versão normalizada (sem acento, em maiúsculas) para comparar.
2. `TermIndex` guarda todos os termos do léxico (nome e sinônimos), também quebrados em
   palavras normalizadas, agrupados pela **primeira palavra** e ordenados do mais longo
   para o mais curto.
3. `SymbolLocator.Locate` anda pelas palavras do texto da esquerda para a direita. Em cada
   posição, pega os termos que começam com aquela palavra e fica com o primeiro que casa
   inteiro, que por causa da ordenação é o mais longo. As palavras consumidas são puladas.

Cada termo achado vira um `TermMatch` com um `Kind`:

| Kind | Significado | Vira link? | Conta como referência? |
|---|---|---|---|
| `Link` | citação normal | sim | sim |
| `Self` | o símbolo citando a si mesmo | não | não |
| `Unlinked` | termo que o dono do texto tem na lista de links desfeitos | não | não |

`Self` e `Unlinked` existem como resultado (em vez de serem simplesmente omitidos) porque
**consomem as palavras**: "parede de fogo" desfeito não pode se desfazer em links para
*Parede* e *Fogo*.

## Links desfeitos à mão

É a única informação sobre links que vai para o arquivo. Cada `Symbol` tem uma lista
`Unlinked` de **termos** (texto). O sentido é: "nas noções e nos impactos deste símbolo,
este termo é palavra comum". O localizador recebe as chaves desses termos
(`UnlinkedTerms.GetKeys`) e marca como `Unlinked` todo termo casado cuja chave está na lista.

- **Vale para o símbolo inteiro**, em todas as ocorrências. Desfazer só uma ocorrência
  ficou de fora de propósito: é raro e exigiria guardar posição.
- **A comparação é pela chave do termo** (`TermIndex.GetTermKey`, sem maiúsculas e sem
  acentos) e pelo termo exato que casou: desfazer "Parede" não desfaz o sinônimo "Paredes"
  nem o composto "Parede de fogo".
- **Na tela:** "Desfazer link" e "Refazer link" no menu de contexto do trecho, e a seção
  "Links desfeitos" do símbolo (fechada por padrão), onde o "×" de cada termo refaz o link.
- **Renomear com troca nos textos:** `LexiconEditor.RenameSymbol` troca também o nome
  antigo nas listas de links desfeitos.
- **Termo órfão** (o símbolo ou sinônimo do outro lado foi apagado ou renomeado sem troca):
  `UnlinkedTerms.Prune` o remove antes de gravar. Até lá ele continua na seção, visível.
- **Arquivo antigo:** registro por posição (`field`, `item`, `start`, `length`) é lido como
  o texto do trecho apontado e regravado como termo no próximo salvamento.
- **Arquivo editado na mão:** item que não é texto com alguma palavra é descartado na leitura.

Em todos os casos de dúvida o comportamento é o mesmo: o link volta. Nunca dá erro.

## A caixa de texto com links

A caixa de texto do WPF (`TextBox`) não aceita cor ou sublinhado por trecho. A que aceita
(`RichTextBox`) trata cada mudança de formatação como uma edição: entra na pilha do Ctrl+Z
e pode mexer no cursor. Remarcar links a cada tecla num `RichTextBox` é a receita para o
"cursor pulando" que a spec proíbe.

A solução é um **adorner**: uma camada de desenho que o WPF põe por cima de um controle sem
alterá-lo. O `LinkTextBox` é um `TextBox` comum, e o `LinkUnderlineAdorner` risca um
sublinhado na cor de link do tema sob cada `TermMatch` de tipo `Link`, perguntando à caixa
onde cada caractere está na tela (`GetRectFromCharacterIndex`). Texto, cursor, seleção e
desfazer continuam 100% nativos.

Consequência assumida: o link é marcado só pelo sublinhado colorido; o texto não muda de cor.

**Leitura e edição.** A coluna do símbolo tem duas telas sobrepostas, e
`LexiconEditorViewModel.IsEditing` decide qual aparece: a ficha de leitura (padrão) ou o
formulário. Trocar de símbolo sempre volta para a leitura.

**Rascunho (Salvar e Cancelar).** O formulário altera o modelo direto, e é isso que mantém
lista, links e diagrama reagindo enquanto se digita. Para o "Cancelar" funcionar, ao abrir o
formulário o view model cria um `LexiconDraft` (Core): uma foto do léxico inteiro em JSON.
"Salvar" só joga a foto fora. "Cancelar" (`DiscardDraft`) restaura o léxico da foto, e como
isso troca os objetos `Symbol`, todos os `SymbolViewModel` são refeitos e a seleção é buscada
de novo pelo Id. Sair do formulário sem escolher passa por `LeaveEditing`, que pergunta se há
alteração. O clique na lista é adiado por um timer de disparo único: refazer a lista dentro
do clique confunde o `ListBox`. O painel guarda como estava o "modificado" quando o
formulário abriu e o devolve no "Cancelar". Na leitura, os
textos são `LinkedTextBlock`: um `TextBlock` montado com pedaços de texto e `Hyperlink`, a
partir dos mesmos `TermMatch` que a caixa de edição usa para sublinhar.

O Ctrl+clique e o menu de contexto fazem o caminho inverso: perguntam à caixa qual
caractere está sob o mouse (`GetCharacterIndexFromPoint`) e procuram o `TermMatch` que o contém.

A remarcação espera 250 ms depois da última tecla (`RELINK_DELAY_MS`). Nesse intervalo os
sublinhados somem, porque as posições antigas já não valem.

## Integração com o Visual Studio

**Abrir o arquivo.** Os atributos de `VisualLelPackage` registram: "arquivo `.lel` abre com
a fábrica `LexiconEditorFactory`". Quando o usuário abre um `.lel`, o VS chama
`CreateEditorInstance`, que devolve um `LexiconEditorPane`.

**O pane é a tela e o documento.** É um editor de visão única: o mesmo objeto é o conteúdo
da aba (o controle WPF) e o "documento" para o VS. É pelas interfaces dele que o VS:

| Precisa de | Interface / método |
|---|---|
| saber se põe o asterisco na aba | `IVsPersistDocData.IsDocDataDirty` |
| salvar (Ctrl+S, Salvar como, fechar) | `IVsPersistDocData.SaveDocData` → `IPersistFileFormat.Save` |
| carregar e recarregar | `LoadDocData`, `ReloadDocData` |
| avisar que o arquivo mudou no disco | `IVsFileChangeEvents.FilesChanged` |

**Arquivo inválido.** Se o `.lel` não puder ser lido, `LoadDocData` mostra o motivo e
devolve `E_ABORT`: a aba não abre. O editor nunca fica em branco sobre um arquivo
problemático, pronto para sobrescrevê-lo.

**Mudança no disco.** O pane compara a data de gravação do arquivo com a da sua última
leitura ou gravação. Igual: é eco do próprio salvar, ignora. Diferente: recarrega, mas
pergunta antes se houver alteração não salva.

**Comandos.** Dois, declarados no `.vsct`. "Léxico (LEL)…" está num grupo
pendurado, por `CommandPlacement`, nos dois submenus "Adicionar" do Solution Explorer (o de
solution/solution folder e o de projeto/pasta). "Validar léxico" só aparece
para arquivos `.lel` graças a um *UI context* (uma condição que o próprio VS avalia, no
caso "o item selecionado termina em .lel"), o que dispensa carregar o pacote só para
decidir se mostra o comando.

**Error List.** `ErrorListReporter` usa o `ErrorListProvider` do VS. Cada problema vira um
item ligado ao caminho do `.lel`; os dois cliques abrem o documento, acham o
`LexiconEditorPane` dentro da aba e selecionam o símbolo.

**Diagrama.** Três peças, cada uma com um papel só:

- `SymbolNeighborhood` (Core, com teste): do grafo de referências, separa os vizinhos em
  "quem cita" e "quem é citado" e resolve a citação mútua. É a única regra do diagrama.
- `NeighborhoodDiagram` (XAML): três colunas comuns do WPF, vizinhos à esquerda, símbolo no
  meio, vizinhos à direita. Quem posiciona as caixas é o próprio WPF; não há cálculo de
  layout no código.
- `DiagramConnectors`: uma camada por trás das caixas que desenha as linhas com seta.

A ligação entre as duas últimas: depois que o WPF posiciona as caixas (evento
`LayoutUpdated`), o code-behind do diagrama pergunta onde cada caixa foi parar e entrega os
pontos para a camada de linhas. Esse evento dispara muito; `SetConnectors` não faz nada
quando os pontos são os mesmos, e é isso que impede o redesenho em ciclo.

O diagrama é recalculado no mesmo lugar que o rodapé "Referenciado por"
(`LexiconEditorViewModel.RefreshLinks`), então anda junto com os links enquanto se digita.

**Tema.** As cores vêm de recursos do VS (`VsBrushes`, `VsResourceKeys`,
`EnvironmentColors`) usados como `DynamicResource`, então acompanham a troca de tema. As
chaves ficam em `ThemeKeys.cs`, em C#, para o compilador conferir que existem.

## Teclado dentro da aba (ponto de atenção)

O VS traduz teclas em comandos globais antes de entregá-las ao conteúdo da aba. Em janelas
WPF o próprio VS costuma deixar passar a edição de texto (digitar, Backspace, setas,
Ctrl+C/V/Z), e é com isso que este editor conta: não há código nosso interceptando teclas.

Se o teste manual mostrar alguma tecla que não chega à caixa de texto, o lugar de corrigir é
o `LexiconEditorPane`: sobrescrever `PreProcessMessage` para repassar ao WPF as mensagens de
teclado quando o foco está numa caixa de texto. Isso **não** foi feito por precaução porque,
sem poder testar dentro do VS, um interceptador de teclas errado quebraria a digitação que
hoje funciona.

## Alternativas descartadas

| Alternativa | Por que não |
|---|---|
| DSL Tools / Modeling SDK | Usado em 2017; as caixas só mostram texto puro e o projeto morreu nele. |
| Canvas com caixas e setas | Custo alto (arrastar, zoom, layout) e, com léxico circular, as setas ficam ilegíveis. Fica para quando esta base estiver madura. |
| Arquivo de texto com marcações | Obrigaria a editar uma sintaxe na mão. |
| `RichTextBox` para os links | Formatação entra no Ctrl+Z e mexe no cursor. |
| Gravar os links no arquivo | Criar um símbolo novo exigiria reescrever todas as descrições; o diff do git ficaria ilegível. |
| Guardar o link desfeito pela posição no texto (`item`, `start`, `length`) | Foi a primeira versão. O registro precisava ser deslocado a cada tecla e quebrava com reordenação de noções, merge do git e edição do arquivo por fora do editor. O termo não depende de posição nenhuma. |
| Guardar o link desfeito como "ocorrência nº N da palavra" | Qualquer edição que crie ou remova outra ocorrência antes mudaria o alvo em silêncio. |
| System.Text.Json | O VS já carrega o Newtonsoft 13; outro serializador convida conflito de versão. |
| Community.VisualStudio.Toolkit | Menos uma dependência para quebrar entre versões do VS. |

## Fase 2 (IntelliSense)

Nada foi construído, mas o que ela precisa já existe: `LexiconFile.Load` lê um `.lel` sem
depender do VS nem do editor aberto, e o arquivo tem `version` para o formato evoluir.

## IntelliSense no C# (fase 2)

Ao dar nome a algo no código, o VS sugere os símbolos dos léxicos da solution. O caminho de
uma tecla:

1. O Roslyn (o compilador de C#, que também faz o IntelliSense) consulta todas as peças de
   sugestão registradas, entre elas `LexiconCompletionProvider`.
2. A peça pede a `DeclarationKindDetector` as convenções para a posição do cursor. Lista
   vazia quer dizer "aqui não se dá nome a nada", e ela não sugere.
3. Pede a `CompletionCatalogCache` o catálogo da pasta da solution. Na primeira vez os
   `.lel` são lidos em segundo plano; depois o catálogo fica em memória até algum `.lel`
   mudar no disco (um `FileSystemWatcher` avisa).
4. `CompletionCatalog` devolve os termos (nomes e sinônimos) já convertidos por
   `IdentifierNaming`, e a peça os entrega ao Roslyn.

**Como o VS encontra a peça.** Pelo MEF, o mecanismo de plug-ins do VS: a classe tem o
atributo `ExportCompletionProvider` e a DLL é declarada no manifesto do VSIX como
`MefComponent`. Não há código no projeto VSIX para isso; ele só empacota a DLL.

**Por que o detector olha a árvore de sintaxe e não o texto.** O código, enquanto é
digitado, está incompleto, e ainda assim o Roslyn monta a árvore: `var par` sem ponto e
vírgula já é uma declaração de variável. Decidir por texto ("a palavra anterior é `var`?")
erraria em genéricos, comentários, strings e em tudo que a árvore já resolve.

**Ambiguidade conhecida.** `private string Par` tanto pode virar campo quanto método. O
Roslyn lê como campo até aparecer o `(`. Nesse caso o detector devolve duas convenções
(`_camelCase` e PascalCase) e a lista mostra as duas formas.

**Versão do Roslyn.** O projeto compila contra o Roslyn 4.14 (o do VS 17.14, o mais antigo
aceito) e não o empacota; em VS mais novo, o próprio VS redireciona para a versão dele.

**Testes.** `LexiconCompletionProviderTests` monta uma solution de mentira (`AdhocWorkspace`)
numa pasta temporária com um `.lel`, registra a peça por MEF e pede a lista ao serviço de
sugestões do Roslyn: é o mesmo caminho do VS, menos o VS.

## A extensão do VS Code

**O problema.** Extensão de VS Code é escrita em TypeScript e roda em Node; o Core é C#.
Reescrever as regras de link em TypeScript daria duas implementações para manter iguais.

**A saída.** `Maxsys.VisualLEL.Server` é um programa de console que a extensão inicia
(`dotnet Maxsys.VisualLEL.Server.dll`) e com quem conversa por texto: cada pedido é uma linha
de JSON na entrada do programa, cada resposta uma linha na saída. É o mesmo arranjo que as
extensões de linguagem do VS Code usam (um "language server"), só que com pedidos próprios.

**O servidor não guarda nada.** Todo pedido leva o texto do léxico e a resposta devolve o texto
novo mais a **análise** (símbolos em ordem, links de cada noção e impacto, vizinhos, problemas).
Quem guarda o documento é o VS Code. Um pedido de edição é uma operação pequena
(`setDescription`, `rename`, `unlink`...), aplicada com as mesmas classes que o VSIX usa.

**Editor de texto com outra cara.** O editor é um `CustomTextEditorProvider`: para o VS Code o
`.lel` continua um documento de texto, e a extensão troca a tela por um webview (uma página
HTML dentro da aba). Com isso salvar, o aviso de "modificado", o backup de arquivo não salvo e
o desfazer vêm do VS Code. Cada operação da tela vira uma troca do texto inteiro do documento.

**Quem escreveu?** O documento pode mudar por fora da tela (Ctrl+Z do VS Code, git, o editor de
texto ao lado). A sessão guarda o último texto que ela mesma escreveu; mudança diferente disso
faz a tela recarregar do documento.

**Os Ids.** Um `.lel` escrito à mão pode não ter `id` nos símbolos, e a tela precisa de um Id
fixo para cada um. Ao abrir, o servidor devolve o texto já no formato do editor, com os Ids; a
sessão usa esse texto (`workingText`) nos pedidos seguintes. O arquivo só muda na primeira edição.

**A caixa com links.** No formulário, cada noção é uma `<textarea>` comum com uma camada atrás
(`backdrop`) que repete o texto em cor transparente e só desenha os sublinhados. Ctrl+clique e
botão direito descobrem o link pela posição do sublinhado na tela. A tela espera 300 ms depois
da última tecla para mandar o texto; antes de gravar, a extensão pede o que estiver pendente.

**Rascunho.** Com o formulário aberto, a sessão guarda um rascunho (`Draft`): as operações
mudam o `workingText` e a tela, e o documento fica parado. "Salvar" escreve o `workingText` no
documento; "Cancelar" volta o `workingText` ao texto de quando o formulário abriu. "Novo
símbolo" cria o símbolo já dentro de um rascunho, por isso cancelar o faz sumir. Ctrl+S com o
formulário aberto grava o rascunho.

**Fila.** Os pedidos de uma sessão rodam um de cada vez, na ordem da tela: cada um parte do
texto que o anterior devolveu.

**Rodar e empacotar.** Na pasta `vscode`: `npm run build` publica o Server em `vscode/server` e
compila o TypeScript em `vscode/out`; F5 abre um VS Code de teste com a extensão; `npm run
package` gera o `.vsix`.
