# Visual LEL

Extensão para o Visual Studio 2026 que mantém o **léxico do domínio** dentro da solution,
ao lado do código.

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

## O editor

- **Esquerda:** busca por nome ou sinônimo, lista dos símbolos em ordem alfabética e o
  botão **Novo símbolo**.
- **Direita:** o nome do símbolo como título (clique nele para editar), o tipo, os sinônimos
  como etiquetas e um cartão para cada noção e cada impacto.
- **Rodapé:** "Referenciado por", com uma etiqueta clicável para cada símbolo que cita o atual.

As cores vêm do tema do Visual Studio: a tela acompanha o claro e o escuro.

| Para | Faça |
|---|---|
| Criar símbolo | botão **Novo símbolo**, embaixo da lista |
| Adicionar noção ou impacto | **+ Adicionar noção** / **+ Adicionar impacto**, à direita do título da seção |
| Remover noção ou impacto | o **×** no canto do cartão (aparece com o mouse em cima ou com o cursor na caixa) |
| Adicionar sinônimo | digite na caixa "+ adicionar sinônimo" e aperte Enter ou saia da caixa: o texto vira uma etiqueta; o **×** da etiqueta remove |
| Abrir o símbolo citado num texto | **Ctrl+clique** no trecho sublinhado |
| Voltar ao símbolo visto antes / refazer o caminho | **← Voltar** / **Avançar →** (ou **Alt+←** / **Alt+→**). Seguem o histórico de visitas, como num navegador, e não a ordem da lista |
| Ir para o símbolo de cima / de baixo na lista | clique na lista e use **↑** / **↓** |
| Excluir símbolo | **Excluir símbolo**, no alto à direita, ou tecla Delete na lista |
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
sobre o trecho sublinhado e escolha **Desfazer link**. Aquele trecho, e só ele, deixa de
ser link e não volta a ser linkado sozinho. Para mudar de ideia, botão direito sobre o
mesmo trecho e **Refazer link**.

Se você reescrever o trecho, o registro some junto e o texto novo é tratado normalmente.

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
**desfeitos à mão** são gravados, numa lista `unlinked` do símbolo, com a posição do trecho.
Se você editar o texto na mão e a posição deixar de fazer sentido, o registro é ignorado:
o pior que acontece é o link voltar.

`type` aceita `Unclassified`, `Subject`, `Object`, `Verb` e `State`.

## Para quem vai mexer no código

`CLAUDE.md` (comandos e regras), `docs/DESIGN.md` (arquitetura) e `docs/TESTE-MANUAL.md`
(roteiro de teste na instância experimental).
