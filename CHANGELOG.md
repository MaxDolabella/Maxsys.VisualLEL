# Histórico de versões

As versões valem para as duas extensões (Visual Studio e VS Code), que saem juntas.

## 0.0.1 (prévia) - 2026-12-18

Primeira versão publicada.

### Editor de léxico

- Arquivos `.lel` abrem num editor próprio: lista de símbolos com busca, ficha de leitura e
  formulário de edição com **Salvar** e **Cancelar**.
- Cada símbolo tem nome, tipo, sinônimos, noções e impactos.
- **Links automáticos:** ao escrever uma noção ou um impacto, os símbolos citados viram links.
  Termos compostos têm prioridade ("Parede de fogo" vence "Parede" e "Fogo"), e a comparação
  ignora maiúsculas e acentos.
- **Desfazer link** por termo, com a seção "Links desfeitos" para refazer.
- **Renomear** um símbolo pode trocar o nome também nos textos que o citam.
- **Diagrama** do símbolo selecionado: quem o cita e quem ele cita.
- Navegação entre símbolos com Voltar e Avançar.

### Validação

- Aponta nome vazio, termo repetido, símbolo sem noção ou sem impacto, descrição vazia ou
  repetida, e símbolos isolados, sem referências ou não referenciados.
- No Visual Studio os itens vão para a Error List; no VS Code, para o painel Problemas.

### No código C#

- Os símbolos do léxico aparecem como sugestão no IntelliSense onde se dá nome a algo
  (classe, método, propriedade, variável...), já na convenção de escrita do lugar.

### Outros

- Exportação do léxico para uma página HTML única.
- Formato de arquivo em JSON, igual nas duas extensões.
