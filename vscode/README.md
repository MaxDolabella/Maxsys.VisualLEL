# Visual LEL

> **Note:** this extension's interface and documentation are in Brazilian Portuguese.
> Visual LEL is an editor for the *Language Extended Lexicon* (LEL): a domain glossary kept
> next to the code, where each term has notions and impacts, and terms cited in a description
> become links automatically.

Editor do **léxico do domínio** dentro do VS Code, ao lado do código.

Um LEL (Léxico Ampliado da Linguagem) é um glossário em que cada termo, chamado **símbolo**, tem:

- **noções**: o que o símbolo significa;
- **impactos**: o que ele provoca no negócio.

A regra de ouro do LEL é a **circularidade**: as descrições devem usar outros símbolos do
próprio léxico. A extensão cuida disso: ao escrever, os símbolos citados viram links sozinhos.

## O que ela faz

- **Editor próprio para arquivos `.lel`:** lista de símbolos com busca, ficha de leitura e
  formulário de edição com Salvar e Cancelar.
- **Links automáticos** entre os símbolos, inclusive termos compostos ("Parede de fogo" vence
  "Parede" e "Fogo"), ignorando maiúsculas e acentos.
- **Navegação** de símbolo em símbolo, com Voltar e Avançar (Alt+← e Alt+→).
- **Diagrama** do símbolo selecionado: quem o cita e quem ele cita.
- **Validação** no painel Problemas: símbolos sem noção, sem impacto, isolados, termos repetidos.
- **Sugestões no C#:** os símbolos do léxico aparecem no IntelliSense onde se dá nome a algo.
- **Exportar HTML:** o léxico inteiro numa página única.

## Requisito

Runtime do **.NET 8 ou mais novo** instalado (o comando `dotnet` precisa funcionar no terminal).

## Como começar

1. No Explorador, clique com o botão direito numa pasta e escolha **Novo léxico (LEL)…**.
2. Dê um nome. O arquivo `.lel` é criado e abre no editor.
3. Clique em **Novo símbolo**, preencha nome, noções e impactos, e clique em **Salvar**.
4. Ao citar outro símbolo num texto, ele vira link. Ctrl+clique (na edição) ou clique (na
   leitura) abre o símbolo citado.

Para ver o arquivo como JSON: botão direito na aba > **Reabrir Editor Com...** > Editor de Texto.

## Desfazer um link

Botão direito sobre o link > **Desfazer link**. O termo vira texto comum em todas as descrições
daquele símbolo e aparece na seção **Links desfeitos**, de onde pode ser refeito.

## Visual Studio

Existe uma extensão irmã para o Visual Studio, com o mesmo editor e o mesmo formato de arquivo:
o `.lel` feito num abre no outro.
