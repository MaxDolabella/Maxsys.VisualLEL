# Visual LEL

Extensão para o Visual Studio 2026 e para o VS Code que mantém o **léxico do domínio** dentro
da solution, ao lado do código, e sugere os termos do léxico na hora de dar nome às coisas no C#.

Este documento descreve o editor no Visual Studio. No VS Code a tela e as regras são as mesmas;
o que muda (instalar, criar o arquivo, onde aparecem os problemas) está em
[No VS Code](#no-vs-code).

Um LEL (Léxico Ampliado da Linguagem; em inglês, *Language Extended Lexicon*) é um glossário
em que cada termo, chamado **símbolo**, tem:

- **noções**: o que o símbolo significa;
- **impactos**: o que ele provoca no negócio.

A regra de ouro do LEL é a **circularidade**: as descrições devem usar outros símbolos do
próprio léxico. A extensão cuida disso para você: ao escrever, os símbolos citados viram
links sozinhos.

## Instalar

1. Compile o VSIX (comando no `CLAUDE.md`) ou pegue o `Maxsys.VisualLEL.vsix` pronto.
2. Feche o Visual Studio e dê dois cliques no `.vsix`.

## Criar um léxico

No Solution Explorer, clique com o botão direito na solution, numa solution folder, num
projeto ou numa pasta de projeto e escolha **Adicionar > Léxico (LEL)…**. Dê um nome; o
arquivo `.lel` é criado ali e abre no editor.

Uma solution pode ter vários `.lel` (um por domínio). Os links valem só dentro do mesmo arquivo.

Para começar o léxico de um projeto que já existe, `docs/GERAR-LEL-COM-IA.md` traz um pedido
pronto para colar numa IA: explica o que é o LEL e o formato do arquivo, e pede o `.lel` do projeto.

## O editor

- **Esquerda:** busca por nome ou sinônimo, lista dos símbolos em ordem alfabética e o
  botão **Novo símbolo**.
- **Meio:** a ficha do símbolo selecionado, **só para leitura**: nome, tipo, sinônimos,
  noções e impactos, com os links de um clique. Embaixo, "Referenciado por", com uma
  etiqueta clicável para cada símbolo que cita o atual.
- **Direita:** o diagrama do símbolo selecionado (veja abaixo).

### Ler e editar

Todo símbolo abre para leitura. Para alterar, clique em **Editar** (ou dê dois cliques na
ficha): a ficha vira formulário, com **Salvar** e **Cancelar**.

O que você altera no formulário aparece na tela na hora (os links são remarcados), mas só
entra no léxico com **Salvar**. **Cancelar** descarta tudo e volta para a leitura. Um símbolo
recém-criado já abre no formulário; se for cancelado, deixa de existir.

Sair do formulário de outro jeito (clicar em outro símbolo, num link, em Voltar) com
alterações pergunta se salva ou descarta. Símbolo novo em que nada foi preenchido é
descartado sem pergunta.

"Salvar" não grava o arquivo: para o disco, continua sendo o Ctrl+S. Ctrl+S com o formulário
aberto grava o que está nele, e o formulário continua aberto.

Depois de **Validar**, a ficha de cada símbolo mostra o que a validação apontou nele.

### O diagrama

Mostra o símbolo selecionado no centro e, ligados a ele, só os vizinhos diretos:

- **À esquerda ("Citam este"):** os símbolos que citam o selecionado.
- **À direita ("Este cita"):** os símbolos que o selecionado cita.
- **As setas** vão sempre de quem cita para quem é citado. Cada lado tem a sua cor.
- **Citação mútua** (um cita o outro): o vizinho aparece uma vez só, à esquerda, com **seta de
  duas pontas**.
- **Clicar num vizinho** abre esse símbolo, que passa a ser o centro. O "Voltar" desfaz.
- **Parar o mouse sobre um vizinho** mostra a primeira noção dele.
- Símbolo que não cita e não é citado aparece sozinho, com um aviso.

O diagrama acompanha o que você digita: citar ou deixar de citar um símbolo redesenha as
ligações na hora, sem salvar. Nada dele vai para o arquivo.

A divisória entre a ficha e o diagrama pode ser arrastada, e o botão **Diagrama**, na barra
de cima, esconde e mostra o diagrama (escondido, a ficha fica com o espaço).

As cores vêm do tema do Visual Studio: a tela acompanha o claro e o escuro.

| Para | Faça |
|---|---|
| Criar símbolo | botão **Novo símbolo**, embaixo da lista |
| Alterar um símbolo | **Editar**, ao lado do nome, ou dois cliques na ficha |
| Adicionar noção ou impacto | editando: **+ Adicionar**, à direita do título da seção |
| Remover noção ou impacto | editando: o **×** no canto do cartão (aparece com o mouse em cima ou com o cursor na caixa) |
| Adicionar sinônimo | editando: digite na caixa "+ adicionar sinônimo" e aperte Enter ou saia da caixa: o texto vira uma etiqueta; o **×** da etiqueta remove |
| Abrir o símbolo citado num texto | lendo: **clique** no link. Editando: **Ctrl+clique** no trecho sublinhado |
| Voltar ao símbolo visto antes / refazer o caminho | **← Voltar** / **Avançar →** (ou **Alt+←** / **Alt+→**). Seguem o histórico de visitas, como num navegador, e não a ordem da lista |
| Ir para o símbolo de cima / de baixo na lista | clique na lista e use **↑** / **↓** |
| Excluir símbolo | editando: **Excluir símbolo**, no alto do formulário. Ou a tecla Delete na lista |
| Salvar | Ctrl+S, como qualquer arquivo |

Nada vai para o disco antes do Ctrl+S. Fechar a aba sem salvar descarta tudo, inclusive
exclusões e renomeações.

## Como os links funcionam

Considere os símbolos **Parede**, **Fogo** e **Parede de fogo**.

1. **Palavras inteiras.** "fogo" não casa dentro de "fogoso". O hífen une: "guarda-chuva"
   não vira link para "Chuva".
2. **Maiúsculas e acentos não importam.** "PAREDE DE FOGO" e "parede de fogo" são o mesmo termo.
3. **O maior termo ganha.** "a parede de fogo avançou" tem **um** link, para *Parede de
   fogo*, e não dois.
4. **Quem começa antes ganha.** Com o símbolo *Fogo amigo*, o texto "parede de fogo amigo"
   vira o link *Parede de fogo* e "amigo" fica solto.
5. **Plural é sinônimo.** "paredes de fogo" só vira link se você cadastrar "Paredes de
   fogo" como sinônimo. A extensão não adivinha plural.
6. **Um símbolo não linka para si mesmo.** O próprio nome, dentro das próprias descrições,
   fica como texto comum.
7. **Link desfeito não volta.** Veja abaixo.

### Desfazer um link

Às vezes a palavra é a mesma mas o sentido não é o do símbolo. Clique com o botão direito
sobre o trecho sublinhado e escolha **Desfazer link**. O termo deixa de ser link em todas
as noções e impactos **daquele símbolo** e não volta a ser linkado sozinho; nos outros
símbolos ele continua virando link. Para mudar de ideia, botão direito sobre o mesmo trecho
e **Refazer link**.

Os termos desfeitos de um símbolo aparecem na seção **Links desfeitos**, abaixo dos
impactos (fechada por padrão). O **×** de cada termo refaz o link.

### Renomear

Ao mudar o nome de um símbolo citado em outras descrições, o editor pergunta se deve
trocar o nome antigo pelo novo nesses textos. Se responder "Não", os links antigos deixam
de existir (o texto passa a não casar com nenhum símbolo).

## Validar

O botão **Validar** (ou **Validar léxico** no menu de contexto do arquivo, ou simplesmente
salvar) manda os problemas para a **Error List** do Visual Studio. Dois cliques num item
abrem o símbolo com problema, e a lista ganha um ⚠ ao lado dele (ou um ⓘ, quando há só informação).

São três níveis, que caem nos três filtros da Error List (Erros, Avisos, Mensagens):

- **Erro:** o léxico está objetivamente errado.
- **Aviso:** indício forte de descrição incompleta; merece revisão.
- **Informação:** só uma observação; pode ser legítimo.

| Problema | Nível |
|---|---|
| Símbolo sem nome | Erro |
| Nome ou sinônimo repetido no léxico | Erro |
| Símbolo sem noção, ou sem impacto | Erro |
| Noção ou impacto vazio ou repetido | Erro |
| Símbolo isolado (não cita ninguém e ninguém o cita) | Aviso |
| Símbolo que não cita nenhum outro | Aviso |
| Símbolo que nenhum outro cita (mas cita alguém) | Informação |

As três últimas vêm da circularidade e nenhuma é erro. Símbolo que **não cita ninguém**
costuma ter descrito por extenso algo que já é símbolo. Símbolo que **ninguém cita** pode
estar certo (um ator principal, por exemplo); quando há problema, ele costuma estar nos
outros símbolos, que falam do conceito sem usar o nome.

## Os símbolos no código (IntelliSense)

Ao **dar nome** a algo num arquivo C#, a lista de sugestões do Visual Studio traz os símbolos
dos léxicos da solution, já escritos como identificador: sem acentos, com as palavras coladas
e na convenção do que você está nomeando. Com o símbolo "Parede de fogo":

| Você está nomeando | Exemplo do que digita | Sugestão |
|---|---|---|
| Classe, struct, record, enum | `class Par` | `ParedeDeFogo` |
| Interface | `interface Par` | `IParedeDeFogo` |
| Método, propriedade, evento | `public void Par` | `ParedeDeFogo` |
| Variável local ou parâmetro | `var par` | `paredeDeFogo` |
| Campo privado | `private readonly string _par` | `_paredeDeFogo` |
| `const` | `private const int PAR` | `PAREDE_DE_FOGO` |
| `static readonly` | `private static readonly string Par` | `ParedeDeFogo` |

- **Sinônimos também são sugeridos**: "Paredes de fogo" vira `ParedesDeFogo`, bom para nome de lista.
- **O nome do léxico aparece ao lado do item**, e o painel de descrição mostra o símbolo, o
  tipo e a primeira noção.
- **Só onde se dá nome.** No meio de uma expressão (`x = par`) o léxico não aparece; ali valem
  as sugestões normais do C#, que continuam todas lá.
- **`private string Par`** ainda pode virar campo ou método, então a lista traz as duas formas
  (`_paredeDeFogo` e `ParedeDeFogo`).
- **Vale o que está salvo.** Um símbolo novo passa a ser sugerido depois do Ctrl+S no léxico,
  sem reabrir a solution.
- São lidos todos os `.lel` da pasta da solution e das subpastas (menos `bin`, `obj`, `.git`,
  `.vs` e `node_modules`), e valem para todos os projetos.

Detalhes da conversão: a pontuação e o hífen separam palavras ("guarda-chuva" →
`GuardaChuva`); nome que começa por número ganha `_` ("3 vias" → `_3Vias`); e nome que daria
uma palavra reservada sai com `@` ("Base" numa variável → `@base`).

## Exportar HTML

O botão **Exportar HTML**, na barra de cima do editor, gera uma página com o léxico inteiro
para quem não tem o Visual Studio. Você escolhe onde gravar e a página abre no navegador.

- **Um arquivo só**, sem dependências: pode ir por e-mail ou para uma pasta compartilhada.
- À esquerda, o índice dos símbolos com uma caixa de busca (nome ou sinônimo); à direita, cada
  símbolo com tipo, sinônimos, noções, impactos e "Referenciado por".
- Os links entre símbolos seguem as mesmas regras do editor, inclusive os links desfeitos à mão.
- A página acompanha o tema claro ou escuro de quem abre, e imprime sem o índice.
- Vai para a página **o que está na tela**, mesmo que você ainda não tenha salvo o `.lel`.

O diagrama não vai para a página.

## O arquivo `.lel`

É JSON, feito para dar diff limpo no git: símbolos em ordem alfabética, propriedades em
ordem fixa, UTF-8.

```json
{
  "version": 1,
  "name": "Combate a incêndio",
  "description": "Vocabulário do domínio.",
  "symbols": [
    {
      "id": "3f2c9a1e-0000-4000-8000-000000000001",
      "name": "Parede de fogo",
      "type": "Object",
      "synonyms": [
        "Paredes de fogo"
      ],
      "notions": [
        "Barreira formada por Fogo ao longo de uma Parede."
      ],
      "impacts": [
        "Impede a passagem do Brigadista."
      ]
    }
  ]
}
```

Os links não aparecem no arquivo: são recalculados a partir do texto toda vez. Só os links
**desfeitos à mão** são gravados, numa lista `unlinked` do símbolo com os termos
(`"unlinked": ["Fogo"]`).

`type` aceita `Unclassified`, `Subject`, `Object`, `Verb` e `State`.

## No VS Code

A mesma tela, com as mesmas regras de link, validação e formato de arquivo: o `.lel` feito num
abre no outro.

**Precisa de:** runtime do .NET 8 ou mais novo instalado (o comando `dotnet` no terminal). As
regras do léxico rodam num programa .NET que a extensão inicia sozinha.

**Instalar:** na pasta `vscode`, rode `npm install` e `npm run package`. Sai um
`visual-lel-0.1.0.vsix`; no VS Code, **Extensões > ... > Instalar do VSIX...**.

**Criar um léxico:** botão direito numa pasta do Explorador > **Novo léxico (LEL)…**, ou o
mesmo comando na paleta (Ctrl+Shift+P). Qualquer arquivo `.lel` abre no editor.

**O que é do VS Code:**

- **O asterisco de "modificado"** da aba só acende no **Salvar** do formulário (no Visual
  Studio acende já na primeira alteração).
- **Salvar o arquivo e desfazer** são os do VS Code: Ctrl+S grava, e Ctrl+Z fora de uma caixa de texto
  desfaz a última alteração do léxico.
- **Validar** manda os problemas para o painel **Problemas**; cada um aponta para a linha do
  símbolo no arquivo. Salvar também valida.
- **Renomear e excluir** perguntam numa caixa do VS Code, com as mesmas opções.
- **Ver o JSON:** botão direito na aba > **Reabrir Editor Com...** > Editor de Texto.
- **Sugestões no C#:** aparecem em arquivos `.cs`, com os `.lel` da pasta aberta no VS Code.

## Para quem vai mexer no código

`CLAUDE.md` (comandos e regras), `docs/DESIGN.md` (arquitetura) e `docs/TESTE-MANUAL.md`
(roteiro de teste na instância experimental). A extensão do VS Code está em `vscode/` e o
programa .NET que ela usa em `src/Maxsys.VisualLEL.Server`; para rodá-la, abra a pasta `vscode`
no VS Code e aperte F5.
