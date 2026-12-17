import * as path from 'path';
import * as vscode from 'vscode';
import { LexiconEditorProvider } from './lexiconEditorProvider';
import { ServerClient } from './serverClient';

const INVALID_FILE_NAME_CHARACTERS = /[\\/:*?"<>|]/;

/** Chamado pelo VS Code quando a extensão é ligada (ao abrir um .lel, um .cs ou rodar um comando dela). */
export function activate(context: vscode.ExtensionContext): void {
    const serverDll = path.join(context.extensionPath, 'server', 'Maxsys.VisualLEL.Server.dll');
    const server = new ServerClient(serverDll);

    const diagnostics = vscode.languages.createDiagnosticCollection('visual-lel');
    const provider = new LexiconEditorProvider(context, server, diagnostics);

    context.subscriptions.push(
        diagnostics,
        { dispose: () => server.dispose() },

        vscode.window.registerCustomEditorProvider(LexiconEditorProvider.viewType, provider, {
            // A tela continua viva com a aba escondida: voltar a ela não perde o símbolo aberto.
            webviewOptions: { retainContextWhenHidden: true },
        }),

        vscode.commands.registerCommand('visualLel.newLexicon', (folder?: vscode.Uri) => createLexicon(server, folder)),
        vscode.commands.registerCommand('visualLel.validate', (file?: vscode.Uri) => validate(provider, file)),
        vscode.commands.registerCommand('visualLel.exportHtml', () => provider.activeSession?.exportHtml()),

        vscode.languages.registerCompletionItemProvider('csharp', new LexiconCompletionProvider(server)));
}

export function deactivate(): void {
    // O servidor é encerrado pelo "dispose" registrado em activate.
}

/** "Novo léxico (LEL)…": pede o nome, cria o arquivo na pasta clicada e abre no editor. */
async function createLexicon(server: ServerClient, clickedFolder?: vscode.Uri): Promise<void> {
    const folder = clickedFolder ?? vscode.workspace.workspaceFolders?.[0]?.uri;
    if (!folder) {
        void vscode.window.showErrorMessage('Visual LEL: abra uma pasta antes de criar um léxico.');
        return;
    }

    const name = await vscode.window.showInputBox({
        title: 'Novo léxico (LEL)',
        prompt: 'Nome do domínio. Vira o nome do arquivo .lel.',
        validateInput: value => validateLexiconName(value),
    });
    if (!name) {
        return;
    }

    const file = vscode.Uri.joinPath(folder, name.trim() + '.lel');

    if (await exists(file)) {
        void vscode.window.showErrorMessage(`Visual LEL: já existe "${path.basename(file.fsPath)}" nessa pasta.`);
        return;
    }

    try {
        const created = await server.request<{ text: string }>('createEmpty', { name: name.trim() });
        await vscode.workspace.fs.writeFile(file, Buffer.from(created.text, 'utf8'));
        await vscode.commands.executeCommand('vscode.openWith', file, LexiconEditorProvider.viewType);
    } catch (error) {
        void vscode.window.showErrorMessage(`Visual LEL: ${error instanceof Error ? error.message : String(error)}`);
    }
}

function validateLexiconName(value: string): string | undefined {
    if (value.trim().length === 0) {
        return 'Informe um nome.';
    }

    return INVALID_FILE_NAME_CHARACTERS.test(value)
        ? 'O nome não pode ter os caracteres \\ / : * ? " < > |'
        : undefined;
}

async function exists(file: vscode.Uri): Promise<boolean> {
    try {
        await vscode.workspace.fs.stat(file);
        return true;
    } catch {
        return false;
    }
}

/** "Validar léxico": vale para o editor em foco ou para o arquivo clicado no explorador. */
async function validate(provider: LexiconEditorProvider, file?: vscode.Uri): Promise<void> {
    if (file && !provider.findSession(file)) {
        // O arquivo ainda não está aberto: abre no editor, que é quem sabe validar.
        await vscode.commands.executeCommand('vscode.openWith', file, LexiconEditorProvider.viewType);
    }

    const session = file ? provider.findSession(file) : provider.activeSession;
    session?.validate(true);
}

/**
 * Sugestões do léxico no IntelliSense do C#. Aparecem só onde se dá nome a algo (classe,
 * método, variável...), já escritas como identificador. Quem decide isso é o servidor,
 * com as mesmas regras da extensão do Visual Studio; aqui só se repassa a lista.
 */
class LexiconCompletionProvider implements vscode.CompletionItemProvider {
    constructor(private readonly server: ServerClient) {
    }

    async provideCompletionItems(document: vscode.TextDocument, position: vscode.Position): Promise<vscode.CompletionItem[]> {
        // Os .lel são procurados na pasta aberta no VS Code que contém o arquivo .cs.
        const folder = vscode.workspace.getWorkspaceFolder(document.uri);
        if (!folder) {
            return [];
        }

        try {
            const result = await this.server.request<{ items: { identifier: string; lexiconName: string; description: string }[] }>(
                'complete', {
                    text: document.getText(),
                    position: document.offsetAt(position),
                    folder: folder.uri.fsPath,
                });

            return result.items.map(entry => {
                const item = new vscode.CompletionItem(
                    { label: entry.identifier, description: entry.lexiconName },
                    vscode.CompletionItemKind.Text);
                item.documentation = entry.description;
                return item;
            });
        } catch {
            // Sem servidor não há sugestão do léxico; as do C# continuam aparecendo.
            return [];
        }
    }
}
