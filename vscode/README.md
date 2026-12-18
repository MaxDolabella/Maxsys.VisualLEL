# Visual LEL

**English** | [Português](#português)

An editor for the **domain lexicon** inside VS Code, next to the code.

LEL stands for *Language Extended Lexicon*. It is a glossary in which each term, called a
**symbol**, has:

- **notions**: what the symbol means;
- **impacts**: what it causes in the business.

The golden rule of LEL is **circularity**: descriptions should use other symbols of the same
lexicon. The extension takes care of that: as you write, the symbols you mention become links
by themselves.

> The extension's interface is in Brazilian Portuguese. Labels below appear as they are on
> screen, with their meaning in parentheses.

## What it does

- **A dedicated editor for `.lel` files:** symbol list with search, a read-only card, and an
  edit form with Salvar (Save) and Cancelar (Cancel).
- **Automatic links** between symbols, including compound terms ("Parede de fogo" wins over
  "Parede" and "Fogo"), ignoring case and accents.
- **Navigation** from symbol to symbol, with Back and Forward (Alt+← and Alt+→).
- **Diagram** of the selected symbol: who mentions it and whom it mentions.
- **Validation** in the Problems panel: symbols without a notion, without an impact, isolated
  symbols, repeated terms.
- **Suggestions in C#:** the lexicon's symbols appear in IntelliSense wherever you name something.
- **Export to HTML:** the whole lexicon in a single page.

## Requirement

The **.NET 8 runtime or newer** installed (the `dotnet` command must work in the terminal).

## Getting started

1. In the Explorer, right-click a folder and choose **Novo léxico (LEL)…** (New lexicon).
2. Give it a name. The `.lel` file is created and opens in the editor.
3. Click **Novo símbolo** (New symbol), fill in name, notions and impacts, and click **Salvar**.
4. When you mention another symbol in a text, it becomes a link. Ctrl+click (while editing) or
   click (while reading) opens the mentioned symbol.

To see the file as JSON: right-click the tab > **Reopen Editor With...** > Text Editor.

## Undoing a link

Right-click the link > **Desfazer link** (Undo link). The term becomes plain text in all
descriptions of that symbol and appears in the **Links desfeitos** (Undone links) section,
from where it can be redone.

## Visual Studio

There is a sister extension for Visual Studio, with the same editor and the same file format:
a `.lel` made in one opens in the other.

---

## Português

Editor do **léxico do domínio** dentro do VS Code, ao lado do código.

LEL é a sigla de *Language Extended Lexicon*, conhecido em português como LAL (Léxico Ampliado
da Linguagem). É um glossário em que cada termo, chamado **símbolo**, tem:

- **noções**: o que o símbolo significa;
- **impactos**: o que ele provoca no negócio.

A regra de ouro do LEL é a **circularidade**: as descrições devem usar outros símbolos do
próprio léxico. A extensão cuida disso: ao escrever, os símbolos citados viram links sozinhos.

### O que ela faz

- **Editor próprio para arquivos `.lel`:** lista de símbolos com busca, ficha de leitura e
  formulário de edição com Salvar e Cancelar.
- **Links automáticos** entre os símbolos, inclusive termos compostos ("Parede de fogo" vence
  "Parede" e "Fogo"), ignorando maiúsculas e acentos.
- **Navegação** de símbolo em símbolo, com Voltar e Avançar (Alt+← e Alt+→).
- **Diagrama** do símbolo selecionado: quem o cita e quem ele cita.
- **Validação** no painel Problemas: símbolos sem noção, sem impacto, isolados, termos repetidos.
- **Sugestões no C#:** os símbolos do léxico aparecem no IntelliSense onde se dá nome a algo.
- **Exportar HTML:** o léxico inteiro numa página única.

### Requisito

Runtime do **.NET 8 ou mais novo** instalado (o comando `dotnet` precisa funcionar no terminal).

### Como começar

1. No Explorador, clique com o botão direito numa pasta e escolha **Novo léxico (LEL)…**.
2. Dê um nome. O arquivo `.lel` é criado e abre no editor.
3. Clique em **Novo símbolo**, preencha nome, noções e impactos, e clique em **Salvar**.
4. Ao citar outro símbolo num texto, ele vira link. Ctrl+clique (na edição) ou clique (na
   leitura) abre o símbolo citado.

Para ver o arquivo como JSON: botão direito na aba > **Reabrir Editor Com...** > Editor de Texto.

### Desfazer um link

Botão direito sobre o link > **Desfazer link**. O termo vira texto comum em todas as descrições
daquele símbolo e aparece na seção **Links desfeitos**, de onde pode ser refeito.

### Visual Studio

Existe uma extensão irmã para o Visual Studio, com o mesmo editor e o mesmo formato de arquivo:
o `.lel` feito num abre no outro.
