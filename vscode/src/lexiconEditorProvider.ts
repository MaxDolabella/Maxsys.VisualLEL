import * as path from 'path';
import * as vscode from 'vscode';
import { ServerClient } from './serverClient';

const RENAME_UPDATE_TEXTS = 'Trocar nos textos';
const RENAME_NAME_ONLY = 'Só renomear';
const DELETE_CONFIRM = 'Excluir';

/** Quanto esperar a tela entregar o que ainda está sendo digitado antes de gravar. */
const FLUSH_TIMEOUT_MS = 800;

/** O que o servidor devolve ao abrir ou editar um léxico. */
interface ServerResult {
    text: string;
    analysis: any;
    outcome?: any;
}

/**
 * Registra o editor próprio dos arquivos .lel. É um "custom text editor": para o VS Code o
 * documento continua sendo um arquivo de texto (por isso salvar, o ponto de "modificado" e
 * o backup de arquivo não salvo funcionam sozinhos); a extensão só troca a tela por um webview.
 */
export class LexiconEditorProvider implements vscode.CustomTextEditorProvider {
    static readonly viewType = 'maxsys.visualLel.editor';

    private readonly sessions = new Set<EditorSession>();

    constructor(
        private readonly context: vscode.ExtensionContext,
        private readonly server: ServerClient,
        private readonly diagnostics: vscode.DiagnosticCollection) {
    }

    resolveCustomTextEditor(document: vscode.TextDocument, panel: vscode.WebviewPanel): void {
        const session = new EditorSession(document, panel, this.context, this.server, this.diagnostics);
        this.sessions.add(session);

        panel.onDidDispose(() => {
            session.dispose();
            this.sessions.delete(session);
        });
    }

    /** O editor de léxico que está em foco, se houver. */
    get activeSession(): EditorSession | undefined {
        return [...this.sessions].find(session => session.isActive);
    }

    findSession(uri: vscode.Uri): EditorSession | undefined {
        return [...this.sessions].find(session => session.uri.toString() === uri.toString());
    }
}

/** Um arquivo .lel aberto numa aba: liga o documento, a tela (webview) e o servidor. */
export class EditorSession {
    /**
     * O texto do léxico no formato do editor, com Id em todo símbolo. É este texto, e não o
     * do documento, que vai nos pedidos ao servidor: assim os Ids não mudam entre um pedido
     * e outro, mesmo que o arquivo original não tivesse Ids.
     */
    private workingText = '';

    /** O último texto que esta sessão escreveu no documento (para reconhecer a própria alteração). */
    private lastWrittenText: string | undefined;

    /** Fila: os pedidos ao servidor rodam um de cada vez, na ordem em que a tela os fez. */
    private queue: Promise<void> = Promise.resolve();

    private nextFlushId = 1;
    private readonly flushWaiters = new Map<number, () => void>();
    private readonly disposables: vscode.Disposable[] = [];

    constructor(
        private readonly document: vscode.TextDocument,
        private readonly panel: vscode.WebviewPanel,
        context: vscode.ExtensionContext,
        private readonly server: ServerClient,
        private readonly diagnostics: vscode.DiagnosticCollection) {

        const mediaFolder = vscode.Uri.joinPath(context.extensionUri, 'media');
        panel.webview.options = { enableScripts: true, localResourceRoots: [mediaFolder] };
        panel.webview.html = this.buildHtml(mediaFolder);

        this.disposables.push(
            panel.webview.onDidReceiveMessage(message => this.onMessage(message)),
            vscode.workspace.onDidChangeTextDocument(event => this.onDocumentChanged(event)),
            vscode.workspace.onWillSaveTextDocument(event => this.onWillSave(event)),
            vscode.workspace.onDidSaveTextDocument(saved => this.onSaved(saved)));
    }

    get uri(): vscode.Uri {
        return this.document.uri;
    }

    get isActive(): boolean {
        return this.panel.active;
    }

    dispose(): void {
        this.diagnostics.delete(this.document.uri);
        this.disposables.forEach(disposable => disposable.dispose());
    }

    /** "Validar": manda os problemas para o painel Problemas e marca os símbolos na lista. */
    validate(showProblems: boolean): void {
        this.enqueue(async () => {
            const result = await this.server.request<ServerResult>('open', { text: this.workingText });

            const issueCount = this.publishDiagnostics(result.analysis);
            this.post({ type: 'validated', analysis: result.analysis });

            if (showProblems && issueCount > 0) {
                await vscode.commands.executeCommand('workbench.actions.view.problems');
            } else if (showProblems) {
                void vscode.window.showInformationMessage('Visual LEL: nenhum problema encontrado no léxico.');
            }
        });
    }

    /** "Exportar HTML": pergunta onde gravar, gera a página e a abre no navegador. */
    exportHtml(): void {
        this.enqueue(async () => {
            const baseName = path.basename(this.document.uri.fsPath, path.extname(this.document.uri.fsPath));
            const suggested = vscode.Uri.file(path.join(path.dirname(this.document.uri.fsPath), baseName + '.html'));

            const target = await vscode.window.showSaveDialog({
                title: 'Exportar léxico para HTML',
                defaultUri: suggested,
                filters: { 'Página HTML': ['html'] },
            });
            if (!target) {
                return;
            }

            // Exporta o que está na tela, mesmo que o .lel ainda não tenha sido salvo.
            const result = await this.server.request<{ html: string }>('exportHtml', { text: this.workingText });
            await vscode.workspace.fs.writeFile(target, Buffer.from(result.html, 'utf8'));
            await vscode.env.openExternal(target);
        });
    }

    private onMessage(message: any): void {
        switch (message?.type) {
            case 'ready':
                this.enqueue(() => this.load());
                break;

            case 'op':
                this.enqueue(() => this.applyOperation(message.op, message.tag));
                break;

            case 'rename':
                this.enqueue(() => this.rename(message.symbolId, message.oldName, message.newName));
                break;

            case 'delete':
                this.enqueue(() => this.deleteSymbol(message.symbolId, message.name, message.tag));
                break;

            case 'validate':
                this.validate(true);
                break;

            case 'exportHtml':
                this.exportHtml();
                break;

            case 'openAsText':
                void vscode.commands.executeCommand('vscode.openWith', this.document.uri, 'default');
                break;

            case 'flushed':
                this.flushWaiters.get(message.id)?.();
                break;
        }
    }

    /** Lê o documento e manda o léxico para a tela. Usado ao abrir e quando o texto muda por fora. */
    private async load(): Promise<void> {
        try {
            const result = await this.server.request<ServerResult>('open', {
                text: this.document.getText(),
                name: path.basename(this.document.uri.fsPath, path.extname(this.document.uri.fsPath)),
            });

            this.workingText = result.text;
            this.post({ type: 'model', analysis: result.analysis });
        } catch (error) {
            this.post({ type: 'loadError', message: errorMessage(error) });
        }
    }

    private async applyOperation(operation: object, tag?: object): Promise<void> {
        const result = await this.server.request<ServerResult>('edit', { text: this.workingText, op: operation });
        await this.commit(result, tag);
    }

    /** Guarda o texto novo, escreve no documento (que fica "modificado") e atualiza a tela. */
    private async commit(result: ServerResult, tag?: object): Promise<void> {
        this.workingText = result.text;

        if (normalizeLineBreaks(result.text) !== normalizeLineBreaks(this.document.getText())) {
            this.lastWrittenText = normalizeLineBreaks(result.text);

            const edit = new vscode.WorkspaceEdit();
            edit.replace(this.document.uri, this.wholeDocument(), result.text);
            await vscode.workspace.applyEdit(edit);
        }

        this.post({ type: 'model', analysis: result.analysis, outcome: result.outcome, tag });
    }

    /** Renomear: se o nome é citado em outras descrições, pergunta se troca nesses textos também. */
    private async rename(symbolId: string, oldName: string, newName: string): Promise<void> {
        const counts = await this.server.request<{ textsCitingName: number }>(
            'countCitations', { text: this.workingText, symbolId });

        let updateTexts = false;

        if (counts.textsCitingName > 0) {
            const choice = await vscode.window.showWarningMessage(
                `"${oldName}" é citado em ${counts.textsCitingName} descrição(ões). Trocar por "${newName}" nesses textos?`,
                { modal: true, detail: 'Sem a troca, os links antigos deixam de existir.' },
                RENAME_UPDATE_TEXTS, RENAME_NAME_ONLY);

            if (!choice) {
                // Devolve o nome antigo à caixa.
                this.post({ type: 'renameCancelled', symbolId });
                return;
            }

            updateTexts = choice === RENAME_UPDATE_TEXTS;
        }

        await this.applyOperation({ kind: 'rename', symbolId, newName, updateTexts });
    }

    private async deleteSymbol(symbolId: string, name: string, tag?: object): Promise<void> {
        const counts = await this.server.request<{ descriptionsCiting: number }>(
            'countCitations', { text: this.workingText, symbolId });

        const detail = counts.descriptionsCiting > 0
            ? `Ele é citado em ${counts.descriptionsCiting} descrição(ões); esses links deixarão de existir.`
            : undefined;

        const choice = await vscode.window.showWarningMessage(
            `Excluir "${name}"?`, { modal: true, detail }, DELETE_CONFIRM);

        if (choice === DELETE_CONFIRM) {
            await this.applyOperation({ kind: 'deleteSymbol', symbolId }, tag);
        }
    }

    /**
     * O texto do documento mudou. Se foi esta sessão que escreveu, nada a fazer. Se foi por
     * fora (Ctrl+Z do VS Code, git, outro editor), a tela recarrega do documento.
     */
    private onDocumentChanged(event: vscode.TextDocumentChangeEvent): void {
        if (event.document !== this.document || event.contentChanges.length === 0) {
            return;
        }

        if (normalizeLineBreaks(this.document.getText()) === this.lastWrittenText) {
            return;
        }

        this.enqueue(() => this.load());
    }

    /** Antes de gravar: espera o que está sendo digitado e descarta link desfeito que ficou órfão. */
    private onWillSave(event: vscode.TextDocumentWillSaveEvent): void {
        if (event.document === this.document) {
            event.waitUntil(this.prepareSave());
        }
    }

    private async prepareSave(): Promise<vscode.TextEdit[]> {
        await this.flushScreen();
        await this.queue;

        try {
            const result = await this.server.request<ServerResult>(
                'edit', { text: this.workingText, op: { kind: 'prune' } });

            if (normalizeLineBreaks(result.text) === normalizeLineBreaks(this.document.getText())) {
                return [];
            }

            this.workingText = result.text;
            this.lastWrittenText = normalizeLineBreaks(result.text);
            this.post({ type: 'model', analysis: result.analysis });

            return [vscode.TextEdit.replace(this.wholeDocument(), result.text)];
        } catch {
            // Arquivo que nem léxico é (aberto com erro): grava como está.
            return [];
        }
    }

    /** Pede à tela que entregue agora o texto ainda não enviado (ela espera um instante depois de cada tecla). */
    private flushScreen(): Promise<void> {
        const id = this.nextFlushId++;

        return new Promise<void>(resolve => {
            const finish = () => {
                this.flushWaiters.delete(id);
                resolve();
            };

            this.flushWaiters.set(id, finish);
            setTimeout(finish, FLUSH_TIMEOUT_MS);
            this.post({ type: 'flush', id });
        });
    }

    /** Salvar também valida, como no Visual Studio (sem abrir o painel Problemas). */
    private onSaved(saved: vscode.TextDocument): void {
        if (saved === this.document) {
            this.validate(false);
        }
    }

    /** Converte os problemas da validação em itens do painel Problemas. Devolve quantos são. */
    private publishDiagnostics(analysis: any): number {
        const items: vscode.Diagnostic[] = [];

        for (const symbol of analysis.symbols) {
            const line = this.findSymbolLine(symbol.id);

            for (const issue of symbol.issues) {
                const diagnostic = new vscode.Diagnostic(line, issue.message, toSeverity(issue.severity));
                diagnostic.source = 'Visual LEL';
                items.push(diagnostic);
            }
        }

        this.diagnostics.set(this.document.uri, items);
        return items.length;
    }

    /** A linha do arquivo onde está o Id do símbolo (para o item do painel Problemas apontar para ela). */
    private findSymbolLine(symbolId: string): vscode.Range {
        const offset = this.document.getText().indexOf(`"${symbolId}"`);
        const line = offset < 0 ? 0 : this.document.positionAt(offset).line;

        return this.document.lineAt(line).range;
    }

    private wholeDocument(): vscode.Range {
        const lastLine = this.document.lineAt(this.document.lineCount - 1);
        return new vscode.Range(new vscode.Position(0, 0), lastLine.range.end);
    }

    private post(message: object): void {
        void this.panel.webview.postMessage(message);
    }

    /** Põe a tarefa no fim da fila. Erro vira mensagem para o usuário e não trava a fila. */
    private enqueue(task: () => Promise<void>): void {
        this.queue = this.queue.then(task).catch(error => {
            void vscode.window.showErrorMessage(`Visual LEL: ${errorMessage(error)}`);
        });
    }

    private buildHtml(mediaFolder: vscode.Uri): string {
        const webview = this.panel.webview;
        const script = webview.asWebviewUri(vscode.Uri.joinPath(mediaFolder, 'editor.js'));
        const style = webview.asWebviewUri(vscode.Uri.joinPath(mediaFolder, 'editor.css'));
        const nonce = createNonce();

        // A regra de segurança (CSP) só deixa carregar o estilo e o script da própria extensão.
        return `<!DOCTYPE html>
<html lang="pt-BR">
<head>
    <meta charset="UTF-8">
    <meta http-equiv="Content-Security-Policy"
          content="default-src 'none'; style-src ${webview.cspSource}; script-src 'nonce-${nonce}';">
    <link rel="stylesheet" href="${style}">
</head>
<body>
    <div id="app"></div>
    <script nonce="${nonce}" src="${script}"></script>
</body>
</html>`;
    }
}

function toSeverity(severity: string): vscode.DiagnosticSeverity {
    switch (severity) {
        case 'Error': return vscode.DiagnosticSeverity.Error;
        case 'Warning': return vscode.DiagnosticSeverity.Warning;
        default: return vscode.DiagnosticSeverity.Information;
    }
}

/** O VS Code pode trocar a quebra de linha do texto pela do documento; para comparar, tanto faz. */
function normalizeLineBreaks(text: string): string {
    return text.replace(/\r\n/g, '\n');
}

function errorMessage(error: unknown): string {
    return error instanceof Error ? error.message : String(error);
}

function createNonce(): string {
    const characters = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789';
    let nonce = '';
    for (let i = 0; i < 32; i++) {
        nonce += characters.charAt(Math.floor(Math.random() * characters.length));
    }
    return nonce;
}
