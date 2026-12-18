import * as path from 'path';
import * as vscode from 'vscode';
import { ServerClient } from './serverClient';

const RENAME_UPDATE_TEXTS = 'Trocar nos textos';
const RENAME_NAME_ONLY = 'Só renomear';
const DELETE_CONFIRM = 'Excluir';
const LEAVE_SAVE = 'Salvar';
const LEAVE_DISCARD = 'Descartar';

/**
 * Rascunho: o que existe enquanto o formulário de um símbolo está aberto. As alterações
 * mudam só o texto de trabalho (e a tela); o documento fica como estava até o "Salvar".
 */
interface Draft {
    /** O texto do léxico quando o formulário abriu. É para ele que o "Cancelar" volta. */
    baseText: string;
    /** Verdadeiro quando o formulário é de um símbolo recém-criado em "Novo símbolo". */
    isNewSymbol: boolean;
    /** Verdadeiro depois da primeira alteração feita no formulário. */
    wasTouched: boolean;
}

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

    /** Preenchido enquanto o formulário de edição está aberto na tela. */
    private draft: Draft | undefined;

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

            case 'beginEdit':
                this.enqueue(async () => this.beginDraft(false));
                break;

            case 'saveEdit':
                this.enqueue(() => this.saveDraft({ kind: 'editSaved' }));
                break;

            case 'cancelEdit':
                this.enqueue(() => this.discardDraft({ kind: 'editCancelled' }));
                break;

            case 'leaveEdit':
                this.enqueue(() => this.leaveDraft(message.name, message.then));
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

            // O documento mudou por fora: o rascunho que estava aberto não vale mais.
            this.draft = undefined;
            this.workingText = result.text;
            this.post({ type: 'model', analysis: result.analysis, tag: { kind: 'reloaded' } });
        } catch (error) {
            this.draft = undefined;
            this.post({ type: 'loadError', message: errorMessage(error) });
        }
    }

    private async applyOperation(operation: { kind?: string; [property: string]: unknown }, tag?: object): Promise<void> {
        // "Novo símbolo" já abre o formulário: o símbolo nasce dentro de um rascunho.
        const opensNewSymbolForm = operation.kind === 'addSymbol' && !this.draft;
        if (opensNewSymbolForm) {
            this.beginDraft(true);
        } else if (this.draft) {
            this.draft.wasTouched = true;
        }

        const result = await this.server.request<ServerResult>('edit', { text: this.workingText, op: operation });
        await this.commit(result, tag);
    }

    /**
     * Guarda o texto novo e atualiza a tela. Fora de um rascunho, também escreve no documento
     * (que fica "modificado"). Dentro de um, o documento espera o "Salvar".
     */
    private async commit(result: ServerResult, tag?: object): Promise<void> {
        this.workingText = result.text;

        if (!this.draft) {
            await this.writeDocument();
        }

        this.post({ type: 'model', analysis: result.analysis, outcome: result.outcome, tag });
    }

    /** Põe o texto de trabalho no documento, se for diferente do que está lá. */
    private async writeDocument(): Promise<void> {
        if (normalizeLineBreaks(this.workingText) === normalizeLineBreaks(this.document.getText())) {
            return;
        }

        this.lastWrittenText = normalizeLineBreaks(this.workingText);

        const edit = new vscode.WorkspaceEdit();
        edit.replace(this.document.uri, this.wholeDocument(), this.workingText);
        await vscode.workspace.applyEdit(edit);
    }

    private beginDraft(isNewSymbol: boolean): void {
        if (!this.draft) {
            this.draft = { baseText: this.workingText, isNewSymbol, wasTouched: false };
        }
    }

    /** "Salvar" do formulário: o rascunho vai para o documento. */
    private async saveDraft(tag: object): Promise<void> {
        this.draft = undefined;
        await this.writeDocument();
        await this.postCurrentModel(tag);
    }

    /** "Cancelar" do formulário: o léxico volta a ser o de quando o formulário abriu. */
    private async discardDraft(tag: object): Promise<void> {
        if (this.draft) {
            this.workingText = this.draft.baseText;
            this.draft = undefined;
        }

        await this.postCurrentModel(tag);
    }

    /**
     * O usuário saiu do formulário sem Salvar nem Cancelar. Símbolo novo em que nada foi
     * preenchido é descartado sem pergunta; rascunho sem alteração só fecha; com alteração,
     * pergunta. Fechar a pergunta (Esc) mantém o formulário aberto.
     */
    private async leaveDraft(symbolName: string, then: object): Promise<void> {
        const tag = { kind: 'left', then };
        const draft = this.draft;

        const isUntouchedNewSymbol = draft !== undefined && draft.isNewSymbol && !draft.wasTouched;
        const hasChanges = draft !== undefined
            && normalizeLineBreaks(draft.baseText) !== normalizeLineBreaks(this.workingText);

        if (!draft || isUntouchedNewSymbol || !hasChanges) {
            await this.discardDraft(tag);
            return;
        }

        const choice = await vscode.window.showWarningMessage(
            `Salvar as alterações em "${symbolName}"?`,
            { modal: true, detail: 'O formulário foi deixado sem Salvar nem Cancelar.' },
            LEAVE_SAVE, LEAVE_DISCARD);

        if (choice === LEAVE_SAVE) {
            await this.saveDraft(tag);
        } else if (choice === LEAVE_DISCARD) {
            await this.discardDraft(tag);
        }
    }

    /** Manda para a tela a análise do texto de trabalho como ele está agora. */
    private async postCurrentModel(tag: object): Promise<void> {
        const result = await this.server.request<ServerResult>('open', { text: this.workingText });
        this.post({ type: 'model', analysis: result.analysis, tag });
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
        // Excluir de dentro do formulário: o rascunho é descartado antes. Se o símbolo só
        // existia no rascunho (era novo), descartar já o apagou e não há o que perguntar.
        if (this.draft) {
            const existedBeforeDraft = this.draft.baseText.includes(`"${symbolId}"`);
            if (!existedBeforeDraft) {
                await this.discardDraft(tag ?? { kind: 'editCancelled' });
                return;
            }
        }

        const counts = await this.server.request<{ descriptionsCiting: number }>(
            'countCitations', { text: this.workingText, symbolId });

        const detail = counts.descriptionsCiting > 0
            ? `Ele é citado em ${counts.descriptionsCiting} descrição(ões); esses links deixarão de existir.`
            : undefined;

        const choice = await vscode.window.showWarningMessage(
            `Excluir "${name}"?`, { modal: true, detail }, DELETE_CONFIRM);

        if (choice === DELETE_CONFIRM) {
            if (this.draft) {
                this.workingText = this.draft.baseText;
                this.draft = undefined;
            }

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

    /**
     * Antes de gravar: espera o que está sendo digitado e descarta link desfeito que ficou
     * órfão. Com o formulário aberto, o rascunho entra na gravação.
     */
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

            // Ctrl+S com o formulário aberto grava o que está na tela; o formulário continua
            // aberto e o "Cancelar" passa a voltar para este ponto.
            if (this.draft) {
                this.draft = { baseText: result.text, isNewSymbol: false, wasTouched: false };
            }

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
