# Visual LEL

[Português](README.md) | **English**

An extension for Visual Studio 2026 and VS Code that keeps the **domain lexicon** inside the
solution, next to the code, and suggests the lexicon's terms when you name things in C#.

> The extension's interface is in Brazilian Portuguese. This document shows each button and
> menu label as it appears on screen, with its meaning in parentheses.

This document describes the editor in Visual Studio. In VS Code the screen and the rules are
the same; what differs (installing, creating the file, where problems are shown) is in
[In VS Code](#in-vs-code).

LEL stands for *Language Extended Lexicon* (in Portuguese, LAL: *Léxico Ampliado da
Linguagem*). It is a glossary in which each term, called a **symbol**, has:

- **notions**: what the symbol means;
- **impacts**: what it causes in the business.

The golden rule of LEL is **circularity**: descriptions should use other symbols of the same
lexicon. The extension takes care of that for you: as you write, the symbols you mention
become links by themselves.

## Install

1. Build the VSIX (command in `CLAUDE.md`) or get a ready-made `Maxsys.VisualLEL.vsix`.
2. Close Visual Studio and double-click the `.vsix`.

## Create a lexicon

In Solution Explorer, right-click the solution, a solution folder, a project or a project
folder and choose **Adicionar > Léxico (LEL)…** (Add > Lexicon). Give it a name; the `.lel`
file is created there and opens in the editor.

A solution can have several `.lel` files (one per domain). Links only work inside the same file.

## The editor

- **Left:** search by name or synonym, the list of symbols in alphabetical order, and the
  **Novo símbolo** (New symbol) button.
- **Middle:** the card of the selected symbol, **read-only**: name, type, synonyms, notions
  and impacts, with one-click links. Below it, "Referenciado por" (Referenced by), with a
  clickable tag for each symbol that mentions the current one.
- **Right:** the diagram of the selected symbol (see below).

### Reading and editing

Every symbol opens for reading. To change it, click **Editar** (Edit), or double-click the
card: the card becomes a form, with **Salvar** (Save) and **Cancelar** (Cancel).

What you change in the form shows on screen right away (links are recalculated), but only
becomes part of the lexicon with **Salvar**. **Cancelar** discards everything and goes back to
reading. A newly created symbol opens straight in the form; if cancelled, it ceases to exist.

Leaving the form any other way (clicking another symbol, a link, Back) with changes asks
whether to save or discard. A new symbol with nothing filled in is discarded without asking.

"Salvar" does not write the file: for the disk, it is still Ctrl+S. Ctrl+S with the form open
writes what is in it, and the form stays open.

After **Validar** (Validate), each symbol's card shows what the validation found in it.

### The diagram

It shows the selected symbol in the center and, connected to it, only its direct neighbors:

- **On the left ("Citam este", These mention it):** the symbols that mention the selected one.
- **On the right ("Este cita", It mentions):** the symbols the selected one mentions.
- **Arrows** always go from the one that mentions to the one that is mentioned. Each side has
  its own color.
- **Mutual mention** (each mentions the other): the neighbor appears only once, on the left,
  with a **double-headed arrow**.
- **Clicking a neighbor** opens that symbol, which becomes the center. "Voltar" (Back) undoes it.
- **Hovering over a neighbor** shows its first notion.
- A symbol that neither mentions nor is mentioned appears alone, with a notice.

The diagram follows what you type: mentioning or no longer mentioning a symbol redraws the
connections right away, without saving. Nothing from it goes into the file.

The divider between the card and the diagram can be dragged, and the **Diagrama** button, on
the top bar, hides and shows the diagram (when hidden, the card takes the space).

Colors come from the Visual Studio theme: the screen follows light and dark.

| To | Do |
|---|---|
| Create a symbol | **Novo símbolo** button, below the list |
| Change a symbol | **Editar**, next to the name, or double-click the card |
| Add a notion or an impact | while editing: **+ Adicionar** (Add), to the right of the section title |
| Remove a notion or an impact | while editing: the **×** at the corner of the box (appears on hover or with the cursor in the box) |
| Add a synonym | while editing: type in the "+ adicionar sinônimo" box and press Enter or leave the box: the text becomes a tag; the tag's **×** removes it |
| Open the symbol mentioned in a text | reading: **click** the link. Editing: **Ctrl+click** the underlined text |
| Go back to the previous symbol / redo the path | **← Voltar** / **Avançar →** (or **Alt+←** / **Alt+→**). They follow the visit history, like a browser, not the list order |
| Go to the symbol above / below in the list | click the list and use **↑** / **↓** |
| Delete a symbol | while editing: **Excluir símbolo** (Delete symbol), at the top of the form. Or the Delete key in the list |
| Save | Ctrl+S, like any file |

Nothing goes to disk before Ctrl+S. Closing the tab without saving discards everything,
including deletions and renames.

## How links work

Consider the symbols **Parede** (Wall), **Fogo** (Fire) and **Parede de fogo** (Wall of fire).

1. **Whole words.** "fogo" does not match inside "fogoso". The hyphen joins words:
   "guarda-chuva" does not become a link to "Chuva".
2. **Case and accents do not matter.** "PAREDE DE FOGO" and "parede de fogo" are the same term.
3. **The longest term wins.** "a parede de fogo avançou" has **one** link, to *Parede de
   fogo*, not two.
4. **Whoever starts first wins.** With the symbol *Fogo amigo*, the text "parede de fogo amigo"
   becomes the link *Parede de fogo* and "amigo" is left alone.
5. **Plural is a synonym.** "paredes de fogo" only becomes a link if you register "Paredes de
   fogo" as a synonym. The extension does not guess plurals.
6. **A symbol does not link to itself.** Its own name, inside its own descriptions, stays as
   plain text.
7. **An undone link does not come back.** See below.

### Undoing a link

Sometimes the word is the same but the meaning is not the symbol's. Right-click the
underlined text and choose **Desfazer link** (Undo link). The term stops being a link in all
notions and impacts **of that symbol** and is not linked again by itself; in other symbols it
still becomes a link. To change your mind, right-click the same text and choose **Refazer
link** (Redo link).

A symbol's undone terms appear in the **Links desfeitos** (Undone links) section, below the
impacts (closed by default). Each term's **×** redoes the link.

### Renaming

When you change the name of a symbol mentioned in other descriptions, the editor asks whether
to replace the old name with the new one in those texts. If you answer no, the old links
cease to exist (the text no longer matches any symbol).

## Validating

The **Validar** button (or **Validar léxico** in the file's context menu, or simply saving)
sends the problems to the Visual Studio **Error List**. Double-clicking an item opens the
symbol with the problem, and the list shows a ⚠ next to it (or an ⓘ, when there is only
information).

There are three levels, matching the three Error List filters (Errors, Warnings, Messages):

- **Error:** the lexicon is objectively wrong.
- **Warning:** strong sign of an incomplete description; worth reviewing.
- **Information:** just an observation; it may be legitimate.

| Problem | Level |
|---|---|
| Symbol without a name | Error |
| Name or synonym repeated in the lexicon | Error |
| Symbol without a notion, or without an impact | Error |
| Empty or repeated notion or impact | Error |
| Isolated symbol (mentions nobody and nobody mentions it) | Warning |
| Symbol that mentions no other | Warning |
| Symbol that no other mentions (but mentions someone) | Information |

The last three come from circularity and none is an error. A symbol that **mentions nobody**
has usually described at length something that is already a symbol. A symbol that **nobody
mentions** may be right (a main actor, for example); when there is a problem, it is usually
in the other symbols, which talk about the concept without using its name.

## Symbols in code (IntelliSense)

When you **name** something in a C# file, the Visual Studio suggestion list brings the symbols
of the solution's lexicons, already written as identifiers: without accents, with the words
joined, and in the convention of what you are naming. With the symbol "Parede de fogo":

| You are naming | Example of what you type | Suggestion |
|---|---|---|
| Class, struct, record, enum | `class Par` | `ParedeDeFogo` |
| Interface | `interface Par` | `IParedeDeFogo` |
| Method, property, event | `public void Par` | `ParedeDeFogo` |
| Local variable or parameter | `var par` | `paredeDeFogo` |
| Private field | `private readonly string _par` | `_paredeDeFogo` |
| `const` | `private const int PAR` | `PAREDE_DE_FOGO` |
| `static readonly` | `private static readonly string Par` | `ParedeDeFogo` |

- **Synonyms are suggested too**: "Paredes de fogo" becomes `ParedesDeFogo`, good for naming a list.
- **The lexicon's name appears next to the item**, and the description panel shows the symbol,
  its type and its first notion.
- **Only where a name is given.** In the middle of an expression (`x = par`) the lexicon does
  not appear; the normal C# suggestions apply there, and they are all still present.
- **`private string Par`** can still become a field or a method, so the list brings both forms
  (`_paredeDeFogo` and `ParedeDeFogo`).
- **What counts is what is saved.** A new symbol starts being suggested after Ctrl+S in the
  lexicon, without reopening the solution.
- All `.lel` files in the solution folder and its subfolders are read (except `bin`, `obj`,
  `.git`, `.vs` and `node_modules`), and they apply to all projects.

Conversion details: punctuation and the hyphen separate words ("guarda-chuva" →
`GuardaChuva`); a name starting with a digit gets `_` ("3 vias" → `_3Vias`); and a name that
would be a reserved word comes out with `@` ("Base" in a variable → `@base`).

## Export to HTML

The **Exportar HTML** button, on the editor's top bar, generates a page with the whole lexicon
for people who do not have Visual Studio. You choose where to save it and the page opens in
the browser.

- **A single file**, with no dependencies: it can go by e-mail or to a shared folder.
- On the left, the index of symbols with a search box (name or synonym); on the right, each
  symbol with type, synonyms, notions, impacts and "Referenciado por".
- Links between symbols follow the same rules as the editor, including manually undone links.
- The page follows the light or dark theme of whoever opens it, and prints without the index.
- The page gets **what is on screen**, even if you have not saved the `.lel` yet.

The diagram does not go into the page.

## The `.lel` file

It is JSON, made to give a clean diff in git: symbols in alphabetical order, properties in a
fixed order, UTF-8.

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

Links do not appear in the file: they are recalculated from the text every time. Only
**manually undone** links are stored, in the symbol's `unlinked` list with the terms
(`"unlinked": ["Fogo"]`).

`type` accepts `Unclassified`, `Subject`, `Object`, `Verb` and `State`.

## In VS Code

The same screen, with the same rules for links, validation and file format: a `.lel` made in
one opens in the other.

**Requires:** the .NET 8 runtime or newer installed (the `dotnet` command in the terminal).
The lexicon rules run in a .NET program that the extension starts by itself.

**Install:** in the `vscode` folder, run `npm install` and `npm run package`. It produces a
`visual-lel-<version>.vsix`; in VS Code, **Extensions > ... > Install from VSIX...**.

**Create a lexicon:** right-click a folder in the Explorer > **Novo léxico (LEL)…** (New
lexicon), or the same command in the palette (Ctrl+Shift+P). Any `.lel` file opens in the editor.

**What is specific to VS Code:**

- **The "modified" mark** on the tab only lights up on the form's **Salvar** (in Visual Studio
  it lights up on the first change).
- **Saving the file and undoing** are VS Code's own: Ctrl+S writes, and Ctrl+Z outside a text
  box undoes the last change to the lexicon.
- **Validar** sends the problems to the **Problems** panel; each one points to the symbol's
  line in the file. Saving also validates.
- **Renaming and deleting** ask in a VS Code dialog, with the same options.
- **Seeing the JSON:** right-click the tab > **Reopen Editor With...** > Text Editor.
- **Suggestions in C#:** they appear in `.cs` files, with the `.lel` files of the folder open
  in VS Code.

## For those who will work on the code

`CLAUDE.md` (commands and rules) and `docs/DESIGN.md` (architecture), both in Portuguese. The
VS Code extension is in `vscode/` and the .NET program it uses in
`src/Maxsys.VisualLEL.Server`; to run it, open the `vscode` folder in VS Code and press F5.
