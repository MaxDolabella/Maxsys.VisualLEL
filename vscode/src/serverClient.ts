import { ChildProcessWithoutNullStreams, spawn } from 'child_process';
import * as readline from 'readline';

interface PendingRequest {
    resolve: (result: any) => void;
    reject: (error: Error) => void;
}

/**
 * Conversa com o servidor .NET (Maxsys.VisualLEL.Server), que é quem conhece as regras do
 * léxico. O servidor é um programa de console: recebe um pedido em JSON por linha na
 * entrada e devolve uma resposta em JSON por linha na saída.
 *
 * O programa só é iniciado no primeiro pedido e fica aberto. Se cair, o próximo pedido o
 * inicia de novo.
 */
export class ServerClient {
    private process: ChildProcessWithoutNullStreams | undefined;
    private nextId = 1;
    private readonly pending = new Map<number, PendingRequest>();

    /** @param serverDll Caminho do Maxsys.VisualLEL.Server.dll dentro da extensão. */
    constructor(private readonly serverDll: string) {
    }

    /** Envia um pedido e espera a resposta. Rejeita com a mensagem de erro do servidor. */
    request<T = any>(method: string, params: object): Promise<T> {
        const server = this.ensureStarted();
        const id = this.nextId++;

        return new Promise<T>((resolve, reject) => {
            this.pending.set(id, { resolve, reject });
            server.stdin.write(JSON.stringify({ id, method, params }) + '\n', 'utf8');
        });
    }

    dispose(): void {
        this.process?.kill();
        this.process = undefined;
    }

    private ensureStarted(): ChildProcessWithoutNullStreams {
        if (this.process) {
            return this.process;
        }

        // "dotnet <dll>": usa o runtime do .NET instalado na máquina.
        const server = spawn('dotnet', [this.serverDll], { windowsHide: true });
        this.process = server;

        readline.createInterface({ input: server.stdout }).on('line', line => this.onResponse(line));

        server.on('error', (error: NodeJS.ErrnoException) => {
            const message = error.code === 'ENOENT'
                ? 'O comando "dotnet" não foi encontrado. A extensão Visual LEL precisa do runtime do .NET 8 ou mais novo instalado.'
                : `Não foi possível iniciar o servidor do Visual LEL: ${error.message}`;
            this.onStopped(server, message);
        });

        server.on('exit', () => this.onStopped(server, 'O servidor do Visual LEL parou. Tente de novo.'));

        // Entrada fechada (o programa caiu no meio de um pedido): o "exit" acima trata.
        server.stdin.on('error', () => undefined);

        return server;
    }

    private onResponse(line: string): void {
        let response: { id?: number; result?: any; error?: { message?: string } };
        try {
            response = JSON.parse(line);
        } catch {
            return;
        }

        const request = response.id === undefined ? undefined : this.pending.get(response.id);
        if (!request || response.id === undefined) {
            return;
        }

        this.pending.delete(response.id);

        if (response.error) {
            request.reject(new Error(response.error.message ?? 'Erro desconhecido no servidor do Visual LEL.'));
        } else {
            request.resolve(response.result);
        }
    }

    /** O programa não está mais no ar: quem esperava resposta recebe o erro. */
    private onStopped(server: ChildProcessWithoutNullStreams, message: string): void {
        if (this.process === server) {
            this.process = undefined;
        }

        for (const request of this.pending.values()) {
            request.reject(new Error(message));
        }
        this.pending.clear();
    }
}
