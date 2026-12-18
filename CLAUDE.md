# Maxsys.VisualLEL

Extensão VSIX (SDK clássico, net472) para Visual Studio 2026 que abre arquivos `.lel`
(léxico do domínio: símbolos com noções e impactos) num editor próprio, com links
automáticos entre os símbolos e validação na Error List.

O mesmo editor existe para o VS Code em `vscode/` (TypeScript), que usa o Core por meio do
programa de console `src/Maxsys.VisualLEL.Server` (seção "A extensão do VS Code" do `docs/DESIGN.md`).

Leia primeiro: `docs/DESIGN.md` (arquitetura e como os links são achados) e o `README.md`
(o que o produto faz, do ponto de vista de quem usa).

## Comandos

```
# testes (sem VS): Core e análise de código C#
dotnet test tests/Maxsys.VisualLEL.Core.Tests -p:WarningLevel=0
dotnet test tests/Maxsys.VisualLEL.CodeAnalysis.Tests -p:WarningLevel=0
dotnet test tests/Maxsys.VisualLEL.Server.Tests -p:WarningLevel=0

# extensão do VS Code (dentro de vscode/): publica o Server, compila o TypeScript, gera o .vsix
npm install
npm run build
npm run package

# build do VSIX: precisa do MSBuild do VS 18, `dotnet build` NÃO compila .vsct
"C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\amd64\MSBuild.exe" src\Maxsys.VisualLEL\Maxsys.VisualLEL.csproj -restore -p:Configuration=Debug -p:DeployExtension=false
```

Teste do VSIX é manual, na instância experimental do VS (F5 no projeto `Maxsys.VisualLEL`).

## Regras do repo

- Tudo que dá para decidir sem o VS aberto vai no projeto Core e ganha teste xunit. O VSIX
  só mostra na tela o que o Core calcula. Regra de link, validação ou formato de arquivo
  dentro do VSIX é bug de arquitetura.
- O Core não referencia nada do Visual Studio nem do WPF.
- A extensão do VS Code segue a mesma regra do VSIX: a tela (`vscode/media/editor.js`) só mostra
  a análise que o Server devolve. Operação nova entra no `RequestHandler` com teste xunit.
- `vscode/server`, `vscode/out` e `vscode/node_modules` são gerados (`npm run build`), fora do git.
- `Maxsys.VisualLEL.CodeAnalysis` (sugestões do léxico no IntelliSense do C#) pode usar o Roslyn,
  mas nada do Visual Studio; também é testado com xunit. O pacote do Roslyn fica na versão do VS
  mais antigo aceito (4.14 = VS 17.14) e com `PrivateAssets="all"`, para não ir dentro do VSIX.
- A DLL do CodeAnalysis é declarada no `source.extension.vsixmanifest` como `MefComponent`. Sem
  essa linha o VS não encontra a peça de sugestões.
- Os links **não** são gravados no `.lel`; são recalculados a partir do texto. A única
  exceção é a lista `unlinked` (links desfeitos à mão).
- Ids e GUIDs do `VisualLelPackage.vsct` precisam bater com `PackageIds.cs` e `PackageGuids.cs`.
- O `.vsct` só entra na DLL por causa do item `<VSCTCompile>` do `.csproj`. Sem ele o build passa
  e nenhum comando aparece no VS. Para conferir: a DLL precisa ter o recurso `Menus.ctmenu`.
- `const` em UPPER_SNAKE_CASE (estilo de casa).
- Não empacotar Newtonsoft.Json no VSIX (`ExcludeAssets="runtime"`); o VS fornece.
- Comentários, docs e textos da interface em pt-BR; identificadores em inglês.
- O `README.md` tem uma versão em inglês, `README.en.md`, e a página da loja do VS Code
  (`vscode/README.md`) traz os dois idiomas. Mudou um, atualize os outros.
