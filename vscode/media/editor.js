// A tela do editor de léxico (roda dentro do webview, a página embutida na aba do VS Code).
//
// Esta página NÃO conhece as regras do léxico. Ela mostra a "análise" que a extensão manda
// (símbolos, links de cada texto, vizinhos, problemas) e devolve o que o usuário fez como
// operações ("mudou este texto", "criou símbolo"...). Quem aplica é o servidor .NET.
(function () {
    'use strict';

    const vscode = acquireVsCodeApi();

    const TYPE_LABELS = {
        Unclassified: 'Não classificado',
        Subject: 'Sujeito',
        Object: 'Objeto',
        Verb: 'Verbo',
        State: 'Estado',
    };
    const UNNAMED = '(sem nome)';
    const WARNING_MARKER = '⚠';
    const INFO_MARKER = 'ⓘ';

    // Espera depois da última tecla antes de mandar o texto (e remarcar os links).
    const TYPING_DELAY_MS = 300;
    const CARD_MIN_WIDTH = 300;
    const DIAGRAM_MIN_WIDTH = 180;
    const SVG_NAMESPACE = 'http://www.w3.org/2000/svg';

    const state = {
        model: null,            // a análise mais recente do léxico
        selectedId: null,
        isEditing: false,       // false: ficha de leitura; true: formulário
        returnToId: null,       // símbolo que estava aberto antes de "Novo símbolo" (para o Cancelar)
        search: '',
        history: [],            // símbolos visitados, como num navegador
        historyIndex: -1,
        validation: null,       // Id do símbolo -> problemas da última validação
        unlinkedOpen: new Set(),// símbolos com a seção "Links desfeitos" aberta
        diagramVisible: true,
        loadError: null,
    };

    // Texto digitado e ainda não enviado: { symbolId, field, index, text, timer }.
    let pending = null;
    // Campo que deve receber o foco depois do próximo desenho: { key, selectAll }.
    let focusRequest = null;
    // Verdadeiro enquanto a tela é redesenhada: perder o foco nessa hora não é "sair da caixa".
    let isRendering = false;

    // ------------------------------------------------------------------ utilidades

    /** Cria um elemento. props: class, text, title, on (eventos), data, e o resto vira atributo. */
    function h(tag, props, ...children) {
        const element = document.createElement(tag);

        for (const [name, value] of Object.entries(props || {})) {
            if (value === undefined || value === null || value === false) {
                continue;
            }
            if (name === 'class') {
                element.className = value;
            } else if (name === 'text') {
                element.textContent = value;
            } else if (name === 'on') {
                for (const [eventName, handler] of Object.entries(value)) {
                    element.addEventListener(eventName, handler);
                }
            } else if (name === 'data') {
                Object.assign(element.dataset, value);
            } else {
                element.setAttribute(name, value === true ? '' : value);
            }
        }

        element.append(...children.filter(child => child !== null && child !== undefined && child !== false));
        return element;
    }

    /** Sem acentos e em maiúsculas, para a busca: "Ação" vira "ACAO". */
    function normalize(text) {
        return text.normalize('NFD').replace(/\p{M}/gu, '').toUpperCase();
    }

    function post(message) {
        vscode.postMessage(message);
    }

    function symbolById(id) {
        return state.model ? state.model.symbols.find(symbol => symbol.id === id) : undefined;
    }

    function selectedSymbol() {
        return state.selectedId ? symbolById(state.selectedId) : undefined;
    }

    function displayName(symbol) {
        return symbol.name.trim().length === 0 ? UNNAMED : symbol.name;
    }

    /** Os símbolos que passam pelo filtro da busca (nome ou sinônimo), na ordem da lista. */
    function visibleSymbols() {
        if (!state.model) {
            return [];
        }

        const filter = normalize(state.search.trim());
        if (filter.length === 0) {
            return state.model.symbols;
        }

        return state.model.symbols.filter(symbol =>
            normalize(symbol.name).includes(filter)
            || symbol.synonyms.some(synonym => normalize(synonym).includes(filter)));
    }

    // ------------------------------------------------------------------ envio de operações

    /** Manda o texto que estava esperando o fim da digitação. */
    function flushPending() {
        if (!pending) {
            return;
        }

        clearTimeout(pending.timer);
        const { symbolId, field, index, text } = pending;
        pending = null;

        post({ type: 'op', op: { kind: 'setDescription', symbolId, field, index, text } });
    }

    /** Manda uma operação. Antes, o texto pendente: as operações precisam chegar na ordem. */
    function sendOp(op, tag) {
        flushPending();
        post({ type: 'op', op, tag });
    }

    function scheduleDescription(symbolId, field, index, text) {
        const isSameField = pending
            && pending.symbolId === symbolId && pending.field === field && pending.index === index;
        if (pending && !isSameField) {
            flushPending();
        }
        if (pending) {
            clearTimeout(pending.timer);
        }

        pending = { symbolId, field, index, text, timer: setTimeout(flushPending, TYPING_DELAY_MS) };
    }

    /** Depois de receber uma análise: o que ainda não foi enviado continua valendo na tela. */
    function reapplyPending() {
        if (!pending) {
            return;
        }

        const symbol = symbolById(pending.symbolId);
        const description = symbol ? symbol[pending.field][pending.index] : undefined;
        if (description) {
            description.text = pending.text;
            description.matches = [];
        }
    }

    // ------------------------------------------------------------------ seleção e histórico

    function visit(id) {
        if (state.history[state.historyIndex] === id) {
            return;
        }

        state.history = state.history.slice(0, state.historyIndex + 1);
        state.history.push(id);
        state.historyIndex = state.history.length - 1;
    }

    /** Tira do histórico os símbolos que não existem mais. */
    function cleanHistory() {
        const kept = [];
        let newIndex = -1;

        state.history.forEach((id, position) => {
            const isRepeated = kept.length > 0 && kept[kept.length - 1] === id;
            if (symbolById(id) && !isRepeated) {
                kept.push(id);
            }
            if (position === state.historyIndex) {
                newIndex = kept.length - 1;
            }
        });

        state.history = kept;
        state.historyIndex = Math.min(newIndex, kept.length - 1);
    }

    /**
     * Sair do formulário sem clicar em Salvar nem em Cancelar (clicou em outro símbolo, num
     * link, em Voltar...). Quem decide é a extensão: nada mudou, só fecha; mudou, pergunta se
     * salva ou descarta. Depois ela devolve "then", o que o usuário queria fazer, para a
     * tela continuar de onde parou.
     */
    function requestLeave(then) {
        const symbol = selectedSymbol();

        commitFocusedField();
        flushPending();
        post({ type: 'leaveEdit', name: symbol ? displayName(symbol) : '', then });
    }

    /** Troca o símbolo selecionado. Todo símbolo abre para leitura. */
    function select(id, fromHistory) {
        if (id === state.selectedId) {
            return;
        }

        if (state.isEditing) {
            requestLeave({ kind: 'select', id });
            return;
        }

        state.selectedId = id;
        state.isEditing = false;

        if (id && !fromHistory) {
            visit(id);
        }

        renderAll();
    }

    /** Vai até o símbolo (link, rodapé, diagrama). Se a busca o esconde, limpa a busca. */
    function navigateTo(id) {
        const target = symbolById(id);
        if (!target) {
            return;
        }

        if (state.isEditing) {
            requestLeave({ kind: 'select', id });
            return;
        }

        if (!visibleSymbols().includes(target)) {
            state.search = '';
            shell.search.value = '';
        }

        select(id, false);
    }

    function goBack() {
        if (state.isEditing) {
            requestLeave({ kind: 'back' });
            return;
        }

        if (state.historyIndex > 0) {
            state.historyIndex--;
            navigateThroughHistory();
        }
    }

    function goForward() {
        if (state.isEditing) {
            requestLeave({ kind: 'forward' });
            return;
        }

        if (state.historyIndex < state.history.length - 1) {
            state.historyIndex++;
            navigateThroughHistory();
        }
    }

    function navigateThroughHistory() {
        const id = state.history[state.historyIndex];
        if (!visibleSymbols().some(symbol => symbol.id === id)) {
            state.search = '';
            shell.search.value = '';
        }

        select(id, true);
        renderToolbar();
    }

    // ------------------------------------------------------------------ ações

    function addSymbol() {
        if (state.isEditing) {
            requestLeave({ kind: 'add' });
            return;
        }

        state.returnToId = state.selectedId;
        sendOp({ kind: 'addSymbol' }, { kind: 'added' });
    }

    function deleteSymbol(symbol) {
        flushPending();

        // Guarda o vizinho na lista, para a seleção não cair no vazio depois de apagar.
        const visible = visibleSymbols();
        const position = visible.indexOf(symbol);
        const neighbor = visible[position + 1] || visible[position - 1];

        post({
            type: 'delete',
            symbolId: symbol.id,
            name: displayName(symbol),
            tag: { kind: 'deleted', symbolId: symbol.id, nextId: neighbor ? neighbor.id : null },
        });
    }

    /**
     * Abre o formulário. A partir daqui as alterações ficam num rascunho, guardado pela
     * extensão: aparecem na tela (os links são remarcados), mas só vão para o arquivo com
     * "Salvar". "Cancelar" joga o rascunho fora.
     */
    function startEditing() {
        if (selectedSymbol() && !state.isEditing) {
            post({ type: 'beginEdit' });
            state.isEditing = true;
            state.returnToId = null;
            renderDetail();
        }
    }

    /** "Salvar": confirma o rascunho e volta para a leitura. */
    function saveEditing() {
        commitFocusedField();
        flushPending();
        post({ type: 'saveEdit' });
        state.isEditing = false;
        renderDetail();
    }

    /** "Cancelar": descarta o rascunho, inclusive o que ainda nem foi enviado. */
    function cancelEditing() {
        if (pending) {
            clearTimeout(pending.timer);
            pending = null;
        }

        post({ type: 'cancelEdit' });
        state.isEditing = false;
    }

    /** Confirma o que está digitado na caixa em foco (sinônimo ainda não adicionado, nome...). */
    function commitFocusedField() {
        const active = document.activeElement;
        if (active && shell.detail.contains(active) && typeof active.blur === 'function') {
            active.blur();
        }
    }

    function commitName(input, symbolId) {
        const symbol = symbolById(symbolId);
        const newName = input.value.trim();

        if (symbol && newName !== symbol.name) {
            flushPending();
            post({ type: 'rename', symbolId, oldName: symbol.name, newName });
        }
    }

    function commitSynonym(input, symbolId, keepFocus) {
        const text = input.value.trim();
        if (text.length === 0) {
            return;
        }

        input.value = '';
        sendOp({ kind: 'addSynonym', symbolId, text }, keepFocus ? { kind: 'addedSynonym' } : undefined);
    }

    // ------------------------------------------------------------------ menu de contexto

    function showMenu(event, items) {
        event.preventDefault();

        shell.menu.replaceChildren(...items.map(item => h('div', {
            class: 'menu-item',
            text: item.label,
            on: {
                click: () => {
                    hideMenu();
                    item.run();
                },
            },
        })));

        shell.menu.hidden = false;

        const width = shell.menu.offsetWidth;
        const height = shell.menu.offsetHeight;
        shell.menu.style.left = Math.max(0, Math.min(event.clientX, window.innerWidth - width - 4)) + 'px';
        shell.menu.style.top = Math.max(0, Math.min(event.clientY, window.innerHeight - height - 4)) + 'px';
    }

    function hideMenu() {
        shell.menu.hidden = true;
    }

    /** As opções de link do menu: "Desfazer link" sobre um link, "Refazer link" sobre um desfeito. */
    function linkMenuItems(symbolId, match, term) {
        return match.kind === 'Link'
            ? [{ label: 'Desfazer link', run: () => sendOp({ kind: 'unlink', symbolId, term }) }]
            : [{ label: 'Refazer link', run: () => sendOp({ kind: 'relink', symbolId, term }) }];
    }

    // ------------------------------------------------------------------ estrutura fixa da tela

    const shell = buildShell();

    function buildShell() {
        const parts = {};

        parts.back = h('button', { class: 'flat', text: '← Voltar', title: 'Voltar ao símbolo visto antes (Alt+←)', on: { click: goBack } });
        parts.forward = h('button', { class: 'flat', text: 'Avançar →', title: 'Refazer o caminho (Alt+→)', on: { click: goForward } });
        parts.diagramToggle = h('button', {
            class: 'flat', text: 'Diagrama', title: 'Mostra ou esconde o diagrama',
            on: {
                click: () => {
                    state.diagramVisible = !state.diagramVisible;
                    renderToolbar();
                    renderDiagram();
                },
            },
        });

        const toolbar = h('div', { class: 'toolbar' },
            parts.back,
            parts.forward,
            h('span', { class: 'toolbar-gap' }),
            h('button', { class: 'flat', text: 'Validar', title: 'Valida o léxico e mostra os problemas', on: { click: () => { flushPending(); post({ type: 'validate' }); } } }),
            h('button', { class: 'flat', text: 'Exportar HTML', title: 'Gera uma página com o léxico inteiro', on: { click: () => { flushPending(); post({ type: 'exportHtml' }); } } }),
            h('span', { class: 'toolbar-fill' }),
            parts.diagramToggle);

        parts.search = h('input', {
            class: 'input search', type: 'text', placeholder: 'Buscar', title: 'Filtra por nome ou sinônimo',
            on: {
                input: () => {
                    state.search = parts.search.value;
                    renderList();
                },
            },
        });
        parts.list = h('div', { class: 'list', tabindex: '0', on: { mousedown: onListMouseDown, keydown: onListKeyDown } });

        const left = h('aside', { class: 'left' },
            parts.search,
            parts.list,
            h('button', { class: 'outline new-symbol', text: '+  Novo símbolo', on: { click: addSymbol } }));

        parts.detail = h('div', { class: 'detail' });
        parts.footer = h('div', { class: 'footer' });
        const center = h('section', { class: 'center' }, h('div', { class: 'detail-scroll' }, parts.detail), parts.footer);

        parts.splitter = h('div', { class: 'splitter', title: 'Arraste para mudar a largura da ficha e do diagrama', on: { mousedown: onSplitterMouseDown } });
        parts.diagram = h('aside', { class: 'diagram' });
        parts.menu = h('div', { class: 'menu', hidden: true });

        document.getElementById('app').append(
            toolbar,
            h('div', { class: 'main' }, left, center, parts.splitter, parts.diagram),
            parts.menu);

        return parts;
    }

    // ------------------------------------------------------------------ desenho

    function renderAll() {
        renderToolbar();
        renderList();
        renderDetail();
        renderFooter();
        renderDiagram();
    }

    function renderToolbar() {
        shell.back.disabled = state.historyIndex <= 0;
        shell.forward.disabled = state.historyIndex >= state.history.length - 1;
        shell.diagramToggle.classList.toggle('pressed', state.diagramVisible);
    }

    function renderList() {
        const items = visibleSymbols().map(symbol => {
            const issues = state.validation ? state.validation.get(symbol.id) || [] : [];
            const onlyInfo = issues.every(issue => issue.severity === 'Info');

            return h('div', {
                class: 'list-item' + (symbol.id === state.selectedId ? ' selected' : ''),
                data: { id: symbol.id },
            },
                h('span', { class: 'list-name', text: displayName(symbol) }),
                issues.length > 0 && h('span', {
                    class: 'list-marker',
                    text: onlyInfo ? INFO_MARKER : WARNING_MARKER,
                    title: issues.map(issue => issue.message).join('\n'),
                }));
        });

        shell.list.replaceChildren(...items);

        const selected = shell.list.querySelector('.selected');
        if (selected) {
            selected.scrollIntoView({ block: 'nearest' });
        }
    }

    function onListMouseDown(event) {
        const item = event.target.closest('.list-item');
        if (item) {
            commitFocusedField();
            select(item.dataset.id, false);
        }
    }

    function onListKeyDown(event) {
        const visible = visibleSymbols();
        const position = visible.findIndex(symbol => symbol.id === state.selectedId);

        if (event.key === 'ArrowDown' && position < visible.length - 1) {
            event.preventDefault();
            select(visible[position + 1].id, false);
        } else if (event.key === 'ArrowUp' && position > 0) {
            event.preventDefault();
            select(visible[position - 1].id, false);
        } else if (event.key === 'Delete' && position >= 0) {
            event.preventDefault();
            deleteSymbol(visible[position]);
        }
    }

    function renderDetail() {
        isRendering = true;
        try {
            const symbol = selectedSymbol();

            if (state.loadError) {
                shell.detail.dataset.signature = 'error';
                shell.detail.replaceChildren(buildLoadError());
            } else if (!symbol) {
                shell.detail.dataset.signature = 'empty';
                shell.detail.replaceChildren(h('p', {
                    class: 'hint placeholder',
                    text: state.model && state.model.symbols.length === 0
                        ? 'Este léxico ainda não tem símbolos. Crie o primeiro em "Novo símbolo".'
                        : 'Selecione um símbolo na lista.',
                }));
            } else if (state.isEditing) {
                renderForm(symbol);
            } else {
                shell.detail.dataset.signature = 'card';
                shell.detail.replaceChildren(buildCard(symbol));
            }
        } finally {
            isRendering = false;
        }

        applyFocusRequest();
    }

    function buildLoadError() {
        return h('div', { class: 'load-error' },
            h('p', { text: 'Não foi possível abrir este arquivo como léxico.' }),
            h('p', { class: 'hint', text: state.loadError }),
            h('button', { class: 'outline', text: 'Abrir como texto', on: { click: () => post({ type: 'openAsText' }) } }));
    }

    // ------------------------------------------------------------------ ficha de leitura

    function buildCard(symbol) {
        const issues = state.validation ? state.validation.get(symbol.id) || [] : [];
        const onlyInfo = issues.every(issue => issue.severity === 'Info');

        return h('div', { class: 'card', on: { dblclick: startEditing } },
            h('div', { class: 'card-header' },
                h('h1', { class: 'card-title', text: displayName(symbol) }),
                h('button', {
                    class: 'outline', text: 'Editar',
                    title: 'Abre o símbolo para edição (ou dê dois cliques na ficha)',
                    on: { click: startEditing },
                })),
            symbol.type !== 'Unclassified' && h('span', { class: 'type-chip', text: TYPE_LABELS[symbol.type] }),
            symbol.synonyms.length > 0 && h('p', { class: 'hint also', text: 'Também: ' + symbol.synonyms.join(', ') }),
            issues.length > 0 && h('div', { class: 'issue-box' },
                h('span', { class: 'issue-marker', text: onlyInfo ? INFO_MARKER : WARNING_MARKER }),
                h('span', { class: 'issue-text', text: issues.map(issue => issue.message).join('\n') })),
            sectionTitle('NOÇÕES', 'o que o símbolo é'),
            readDescriptions(symbol, symbol.notions, 'Nenhuma noção ainda.'),
            sectionTitle('IMPACTOS', 'o que ele provoca'),
            readDescriptions(symbol, symbol.impacts, 'Nenhum impacto ainda.'),
            buildUnlinkedSection(symbol));
    }

    function sectionTitle(label, hint, ...extras) {
        return h('div', { class: 'section-title' },
            h('span', { class: 'section-label', text: label }),
            h('span', { class: 'hint', text: hint }),
            ...extras);
    }

    function readDescriptions(symbol, descriptions, emptyText) {
        if (descriptions.length === 0) {
            return h('p', { class: 'hint empty-list', text: emptyText });
        }

        return h('ul', { class: 'read-list' }, ...descriptions.map(description =>
            h('li', {}, linkedText(symbol, description))));
    }

    /** O texto com os links clicáveis; o botão direito oferece desfazer ou refazer o link. */
    function linkedText(symbol, description) {
        const fragment = document.createDocumentFragment();
        const text = description.text;
        let position = 0;

        for (const match of description.matches) {
            const isStale = match.start < position || match.start + match.length > text.length;
            if (isStale) {
                continue;
            }

            fragment.append(text.slice(position, match.start));

            const term = text.substr(match.start, match.length);
            const menu = event => showMenu(event, linkMenuItems(symbol.id, match, term));

            fragment.append(match.kind === 'Link'
                ? h('span', {
                    class: 'link', text: term, title: 'Abrir este símbolo', role: 'link',
                    on: { click: () => navigateTo(match.symbolId), contextmenu: menu },
                })
                : h('span', { class: 'unlinked', text: term, on: { contextmenu: menu } }));

            position = match.start + match.length;
        }

        fragment.append(text.slice(position));
        return fragment;
    }

    /**
     * Seção "Links desfeitos": os termos que ficam como texto comum nas descrições do símbolo.
     * Fechada por padrão; só aparece quando há algum termo. O "×" refaz o link.
     */
    function buildUnlinkedSection(symbol) {
        if (symbol.unlinked.length === 0) {
            return null;
        }

        const isOpen = state.unlinkedOpen.has(symbol.id);
        const toggle = () => {
            if (isOpen) {
                state.unlinkedOpen.delete(symbol.id);
            } else {
                state.unlinkedOpen.add(symbol.id);
            }
            renderDetail();
        };

        return h('div', { class: 'unlinked-section' },
            h('button', {
                class: 'flat section-toggle',
                text: `${isOpen ? '▾' : '▸'} LINKS DESFEITOS (${symbol.unlinked.length})`,
                title: 'Mostra ou esconde os links desfeitos deste símbolo',
                on: { click: toggle, dblclick: event => event.stopPropagation() },
            }),
            isOpen && h('p', {
                class: 'hint',
                text: 'Termos que ficam como texto comum nas descrições deste símbolo. Remova um para o link voltar.',
            }),
            isOpen && h('div', { class: 'chips' }, ...symbol.unlinked.map(term =>
                h('span', { class: 'chip' },
                    h('span', { text: term }),
                    h('button', {
                        class: 'icon', text: '×', title: 'Refazer o link deste termo',
                        on: { click: () => sendOp({ kind: 'relink', symbolId: symbol.id, term }) },
                    })))));
    }

    // ------------------------------------------------------------------ formulário de edição

    /**
     * Desenha o formulário. Se o que mudou foi só texto (mesmo símbolo, mesmas quantidades),
     * atualiza no lugar: recriar as caixas a cada tecla perderia o cursor e o Ctrl+Z da caixa.
     */
    function renderForm(symbol) {
        const signature = [
            'form', symbol.id, symbol.synonyms.join('\u0001'), symbol.notions.length, symbol.impacts.length,
            symbol.unlinked.join('\u0001'), state.unlinkedOpen.has(symbol.id),
        ].join('|');

        if (shell.detail.dataset.signature === signature) {
            updateFormInPlace(symbol);
            return;
        }

        const focused = captureFocus();
        shell.detail.dataset.signature = signature;
        shell.detail.replaceChildren(buildForm(symbol));
        refreshDescriptionBoxes(symbol);
        restoreFocus(focused);
    }

    function buildForm(symbol) {
        const nameInput = h('input', {
            class: 'input title-box', type: 'text', value: symbol.name, data: { key: 'name' },
            title: 'Nome do símbolo. Enter ou sair da caixa confirma.',
        });
        nameInput.addEventListener('blur', () => !isRendering && commitName(nameInput, symbol.id));
        nameInput.addEventListener('keydown', event => {
            if (event.key === 'Enter') {
                nameInput.blur();
            } else if (event.key === 'Escape') {
                nameInput.value = (symbolById(symbol.id) || symbol).name;
            }
        });

        const typeSelect = h('select', { class: 'input type-select', data: { key: 'type' } },
            ...Object.entries(TYPE_LABELS).map(([value, label]) =>
                h('option', { value, text: label, selected: value === symbol.type })));
        typeSelect.addEventListener('change', () => sendOp({ kind: 'setType', symbolId: symbol.id, type: typeSelect.value }));

        const synonymInput = h('input', {
            class: 'input synonym-box', type: 'text', placeholder: '+ adicionar sinônimo', data: { key: 'synonym' },
            title: 'Digite e aperte Enter (ou saia da caixa) para adicionar.',
        });
        synonymInput.addEventListener('blur', () => !isRendering && commitSynonym(synonymInput, symbol.id, false));
        synonymInput.addEventListener('keydown', event => {
            if (event.key === 'Enter') {
                commitSynonym(synonymInput, symbol.id, true);
            }
        });

        return h('div', { class: 'form' },
            h('div', { class: 'form-header' },
                h('span', { class: 'section-label', text: 'EDITANDO' }),
                h('span', { class: 'toolbar-fill' }),
                h('button', { class: 'flat', text: 'Excluir símbolo', on: { click: () => deleteSymbol(symbolById(symbol.id) || symbol) } }),
                h('button', {
                    class: 'outline', text: 'Cancelar', title: 'Descarta as alterações e fecha o formulário',
                    on: {
                        // Sem isto, o clique tiraria o foco da caixa em edição, e sair da caixa
                        // confirma o que está digitado nela: justo o que o Cancelar não quer.
                        mousedown: event => event.preventDefault(),
                        click: cancelEditing,
                    },
                }),
                h('button', { class: 'primary', text: 'Salvar', title: 'Confirma as alterações e volta para a leitura', on: { click: saveEditing } })),
            nameInput,
            h('div', { class: 'section-label field-label', text: 'TIPO' }),
            typeSelect,
            h('div', { class: 'section-label field-label', text: 'SINÔNIMOS' }),
            h('p', { class: 'hint', text: 'Outras formas de escrever: plural, flexão, sigla.' }),
            h('div', { class: 'chips' },
                ...symbol.synonyms.map((synonym, index) =>
                    h('span', { class: 'chip' },
                        h('span', { text: synonym }),
                        h('button', {
                            class: 'icon', text: '×', title: 'Remover sinônimo',
                            on: { click: () => sendOp({ kind: 'removeSynonym', symbolId: symbol.id, index }) },
                        }))),
                synonymInput),
            descriptionSection(symbol, 'notions', 'NOÇÕES', 'o que o símbolo é', 'Adicionar noção', 'Nenhuma noção ainda.'),
            descriptionSection(symbol, 'impacts', 'IMPACTOS', 'o que ele provoca', 'Adicionar impacto', 'Nenhum impacto ainda.'),
            buildUnlinkedSection(symbol));
    }

    function descriptionSection(symbol, field, label, hint, addTitle, emptyText) {
        const addButton = h('button', {
            class: 'flat', text: '+  Adicionar', title: addTitle,
            on: { click: () => sendOp({ kind: 'addDescription', symbolId: symbol.id, field }, { kind: 'addedDescription', field }) },
        });

        const descriptions = symbol[field];

        return h('div', { class: 'description-section' },
            sectionTitle(label, hint, h('span', { class: 'toolbar-fill' }), addButton),
            descriptions.length === 0
                ? h('p', { class: 'hint empty-list', text: emptyText })
                : h('div', {}, ...descriptions.map((description, index) => descriptionBox(symbol, field, index, description))));
    }

    /**
     * Uma caixa de noção ou impacto. O sublinhado dos links é desenhado numa camada por trás
     * da caixa (o "backdrop"), com o mesmo texto e a mesma quebra de linha: a caixa em si
     * continua uma caixa de texto comum, com cursor, seleção e Ctrl+Z nativos.
     */
    function descriptionBox(symbol, field, index, description) {
        const backdrop = h('div', { class: 'backdrop' });
        const textarea = h('textarea', { class: 'description-text', rows: '1', spellcheck: 'false', data: { key: `${field}:${index}` } });
        textarea.value = description.text;

        const box = h('div', { class: 'description-box' },
            backdrop,
            textarea,
            h('button', {
                class: 'icon remove', text: '×', title: 'Remover',
                on: { click: () => sendOp({ kind: 'removeDescription', symbolId: symbol.id, field, index }) },
            }));

        textarea.addEventListener('input', () => {
            const current = symbolById(symbol.id);
            if (current && current[field][index]) {
                // Vale na tela já; os links somem até a remarcação (melhor que sublinhado torto).
                current[field][index].text = textarea.value;
                current[field][index].matches = [];
            }

            resize(textarea);
            backdrop.replaceChildren();
            scheduleDescription(symbol.id, field, index, textarea.value);
        });

        textarea.addEventListener('blur', () => !isRendering && flushPending());

        // Ctrl+clique no trecho sublinhado abre o símbolo citado.
        textarea.addEventListener('click', event => {
            const match = event.ctrlKey ? matchAt(box, event.clientX, event.clientY) : null;
            if (match && match.kind === 'Link') {
                navigateTo(match.symbolId);
            }
        });

        // Botão direito sobre um trecho de link (ou de link desfeito) mostra a opção de link.
        // Fora desses trechos fica o menu normal do VS Code (recortar, copiar, colar).
        textarea.addEventListener('contextmenu', event => {
            const match = matchAt(box, event.clientX, event.clientY);
            if (match) {
                const term = textarea.value.substr(match.start, match.length);
                showMenu(event, linkMenuItems(symbol.id, match, term));
            }
        });

        return box;
    }

    /** A caixa cresce com o texto, sem barra de rolagem própria (a camada de trás acompanha). */
    function resize(textarea) {
        textarea.style.height = 'auto';
        textarea.style.height = textarea.scrollHeight + 'px';
    }

    /** Redesenha a camada dos sublinhados de uma caixa. */
    function paintLinks(box, description) {
        const backdrop = box.querySelector('.backdrop');
        const textarea = box.querySelector('textarea');

        backdrop.replaceChildren();
        box.matches_ = [];

        // Texto da caixa diferente do analisado: há digitação a caminho; os links voltam na próxima análise.
        if (textarea.value !== description.text) {
            return;
        }

        const text = description.text;
        let position = 0;

        description.matches.forEach(match => {
            const isStale = match.start < position || match.start + match.length > text.length;
            if (isStale) {
                return;
            }

            backdrop.append(text.slice(position, match.start));
            backdrop.append(h('span', {
                class: match.kind === 'Link' ? 'mark-link' : 'mark-unlinked',
                text: text.substr(match.start, match.length),
                data: { match: String(box.matches_.length) },
            }));

            box.matches_.push(match);
            position = match.start + match.length;
        });

        // O espaço no fim garante a altura da última linha quando o texto termina em quebra.
        backdrop.append(text.slice(position) + ' ');
    }

    /** O termo (link ou link desfeito) que está sob o ponto da tela, ou null. */
    function matchAt(box, x, y) {
        for (const mark of box.querySelectorAll('.backdrop [data-match]')) {
            for (const rectangle of mark.getClientRects()) {
                const isInside = x >= rectangle.left && x <= rectangle.right && y >= rectangle.top && y <= rectangle.bottom;
                if (isInside) {
                    return box.matches_[Number(mark.dataset.match)];
                }
            }
        }

        return null;
    }

    /** Ajusta a altura e os sublinhados de todas as caixas de noção e impacto. */
    function refreshDescriptionBoxes(symbol) {
        for (const textarea of shell.detail.querySelectorAll('textarea[data-key]')) {
            const [field, index] = textarea.dataset.key.split(':');
            const description = symbol[field][Number(index)];
            if (description) {
                resize(textarea);
                paintLinks(textarea.parentElement, description);
            }
        }
    }

    function updateFormInPlace(symbol) {
        const nameInput = shell.detail.querySelector('[data-key="name"]');
        if (nameInput && nameInput !== document.activeElement) {
            nameInput.value = symbol.name;
        }

        const typeSelect = shell.detail.querySelector('[data-key="type"]');
        if (typeSelect) {
            typeSelect.value = symbol.type;
        }

        for (const textarea of shell.detail.querySelectorAll('textarea[data-key]')) {
            const [field, index] = textarea.dataset.key.split(':');
            const description = symbol[field][Number(index)];

            // A caixa em foco é de quem está digitando: o texto dela não é trocado por baixo.
            if (description && textarea !== document.activeElement && textarea.value !== description.text) {
                textarea.value = description.text;
            }
        }

        refreshDescriptionBoxes(symbol);
    }

    /** Guarda qual caixa tem o foco (e o que está digitado nela) antes de recriar o formulário. */
    function captureFocus() {
        const active = document.activeElement;
        if (!active || !shell.detail.contains(active) || !active.dataset.key) {
            return null;
        }

        return {
            key: active.dataset.key,
            value: active.value,
            start: active.selectionStart,
            end: active.selectionEnd,
        };
    }

    function restoreFocus(focused) {
        const target = focused ? shell.detail.querySelector(`[data-key="${focused.key}"]`) : null;
        if (!target) {
            return;
        }

        if (target.tagName !== 'SELECT' && target.value !== focused.value) {
            target.value = focused.value;

            if (target.tagName === 'TEXTAREA') {
                resize(target);
                target.parentElement.querySelector('.backdrop').replaceChildren();
            }
        }

        target.focus();
        if (typeof focused.start === 'number') {
            target.setSelectionRange(focused.start, focused.end);
        }
    }

    function applyFocusRequest() {
        if (!focusRequest) {
            return;
        }

        const target = shell.detail.querySelector(`[data-key="${focusRequest.key}"]`);
        if (target) {
            target.focus();
            if (focusRequest.selectAll) {
                target.select();
            }
        }

        focusRequest = null;
    }

    // ------------------------------------------------------------------ rodapé

    function renderFooter() {
        const symbol = selectedSymbol();
        shell.footer.hidden = !symbol;
        if (!symbol) {
            return;
        }

        const citingIds = new Set(symbol.citedBy.map(neighbor => neighbor.id));
        const citing = state.model.symbols.filter(other => citingIds.has(other.id));

        shell.footer.replaceChildren(
            h('div', { class: 'section-title' },
                h('span', { class: 'section-label', text: 'REFERENCIADO POR' }),
                citing.length === 0 && h('span', { class: 'hint', text: 'ninguém' })),
            h('div', { class: 'chips' }, ...citing.map(other => h('button', {
                class: 'link-chip', text: displayName(other), title: 'Abrir este símbolo',
                on: { click: () => navigateTo(other.id) },
            }))));
    }

    // ------------------------------------------------------------------ diagrama

    function renderDiagram() {
        shell.diagram.hidden = !state.diagramVisible;
        shell.splitter.hidden = !state.diagramVisible;
        shell.diagram.parentElement.classList.toggle('no-diagram', !state.diagramVisible);
        if (!state.diagramVisible) {
            return;
        }

        const symbol = selectedSymbol();
        if (!symbol) {
            shell.diagram.replaceChildren(h('p', {
                class: 'hint placeholder',
                text: 'Selecione um símbolo para ver quem o cita e quem ele cita.',
            }));
            return;
        }

        const citedBy = neighborsInListOrder(symbol.citedBy);
        const cites = neighborsInListOrder(symbol.cites);
        const isIsolated = citedBy.length === 0 && cites.length === 0;

        const wires = document.createElementNS(SVG_NAMESPACE, 'svg');
        wires.setAttribute('class', 'wires');

        shell.diagram.replaceChildren(
            h('div', { class: 'legend' },
                h('span', { class: 'legend-left', text: 'CITAM ESTE' }),
                h('span', { class: 'legend-right', text: 'ESTE CITA' })),
            h('div', { class: 'graph' },
                wires,
                h('div', { class: 'graph-column side-left' }, ...citedBy.map(neighborBox)),
                h('div', { class: 'graph-column side-center' },
                    h('div', { class: 'node center-node', text: displayName(symbol) })),
                h('div', { class: 'graph-column side-right' }, ...cites.map(neighborBox))),
            // Sem vizinho nenhum, o aviso; senão, texto vazio (um "false" aqui apareceria escrito na tela).
            isIsolated ? h('p', { class: 'hint isolated', text: 'Não cita nenhum símbolo e nenhum símbolo o cita.' }) : '');

        drawWires();
    }

    function neighborsInListOrder(neighbors) {
        const byId = new Map(neighbors.map(neighbor => [neighbor.id, neighbor]));

        return state.model.symbols
            .filter(symbol => byId.has(symbol.id))
            .map(symbol => ({ symbol, mutual: byId.get(symbol.id).mutual }));
    }

    function neighborBox(neighbor) {
        const firstNotion = neighbor.symbol.notions.map(notion => notion.text.trim()).find(text => text.length > 0);

        let summary = displayName(neighbor.symbol);
        if (firstNotion) {
            summary += '\n' + firstNotion;
        }
        if (neighbor.mutual) {
            summary += '\n(citação mútua: um cita o outro)';
        }

        return h('div', {
            class: 'node neighbor-node',
            text: displayName(neighbor.symbol),
            title: summary,
            data: { mutual: neighbor.mutual ? 'true' : 'false' },
            on: { click: () => navigateTo(neighbor.symbol.id) },
        });
    }

    /** Desenha as setas entre as caixas do diagrama, sempre de quem cita para quem é citado. */
    function drawWires() {
        const graph = shell.diagram.querySelector('.graph');
        const wires = shell.diagram.querySelector('.wires');
        const center = shell.diagram.querySelector('.center-node');
        if (!graph || !wires || !center) {
            return;
        }

        const frame = graph.getBoundingClientRect();
        wires.setAttribute('width', String(graph.scrollWidth));
        wires.setAttribute('height', String(graph.scrollHeight));
        wires.replaceChildren(createArrowHeads());

        const centerBox = center.getBoundingClientRect();
        const centerY = centerBox.top + centerBox.height / 2 - frame.top;

        for (const node of graph.querySelectorAll('.side-left .neighbor-node')) {
            const box = node.getBoundingClientRect();
            const isMutual = node.dataset.mutual === 'true';

            // O vizinho da esquerda cita o símbolo do centro: a ponta fica no centro.
            wires.append(createWire(
                box.right - frame.left, box.top + box.height / 2 - frame.top,
                centerBox.left - frame.left, centerY,
                'wire-left', isMutual));
        }

        for (const node of graph.querySelectorAll('.side-right .neighbor-node')) {
            const box = node.getBoundingClientRect();

            // O símbolo do centro cita o vizinho da direita: a ponta fica no vizinho.
            wires.append(createWire(
                centerBox.right - frame.left, centerY,
                box.left - frame.left, box.top + box.height / 2 - frame.top,
                'wire-right', false));
        }
    }

    function createArrowHeads() {
        const definitions = document.createElementNS(SVG_NAMESPACE, 'defs');

        for (const side of ['left', 'right']) {
            const marker = document.createElementNS(SVG_NAMESPACE, 'marker');
            marker.setAttribute('id', `head-${side}`);
            marker.setAttribute('viewBox', '0 0 10 10');
            marker.setAttribute('refX', '9');
            marker.setAttribute('refY', '5');
            marker.setAttribute('markerWidth', '7');
            marker.setAttribute('markerHeight', '7');
            // Serve para as duas pontas: na ponta inicial o desenho é virado sozinho.
            marker.setAttribute('orient', 'auto-start-reverse');

            const head = document.createElementNS(SVG_NAMESPACE, 'path');
            head.setAttribute('d', 'M 0 0 L 10 5 L 0 10 z');
            head.setAttribute('class', `head-${side}`);

            marker.append(head);
            definitions.append(marker);
        }

        return definitions;
    }

    function createWire(fromX, fromY, toX, toY, cssClass, hasTwoHeads) {
        const middleX = (fromX + toX) / 2;
        const side = cssClass === 'wire-left' ? 'left' : 'right';

        const wire = document.createElementNS(SVG_NAMESPACE, 'path');
        wire.setAttribute('d', `M ${fromX} ${fromY} C ${middleX} ${fromY}, ${middleX} ${toY}, ${toX} ${toY}`);
        wire.setAttribute('class', `wire ${cssClass}`);
        wire.setAttribute('marker-end', `url(#head-${side})`);
        if (hasTwoHeads) {
            wire.setAttribute('marker-start', `url(#head-${side})`);
        }

        return wire;
    }

    function onSplitterMouseDown(event) {
        event.preventDefault();

        const main = shell.diagram.parentElement;
        const center = shell.detail.closest('.center');

        // A divisória muda a largura da ficha; o diagrama fica com o que sobrar.
        const onMove = moveEvent => {
            const cardLeft = center.getBoundingClientRect().left;
            const largest = main.getBoundingClientRect().right - cardLeft - DIAGRAM_MIN_WIDTH;
            const wanted = moveEvent.clientX - cardLeft;
            const width = Math.max(CARD_MIN_WIDTH, Math.min(wanted, largest));

            center.style.width = width + 'px';
            drawWires();
        };

        const onUp = () => {
            document.removeEventListener('mousemove', onMove);
            document.removeEventListener('mouseup', onUp);
        };

        document.addEventListener('mousemove', onMove);
        document.addEventListener('mouseup', onUp);
    }

    // ------------------------------------------------------------------ mensagens da extensão

    function applyModel(message) {
        state.model = message.analysis;
        state.loadError = null;
        reapplyPending();

        const tag = message.tag || {};
        const outcome = message.outcome || {};

        if (tag.kind === 'added' && outcome.symbolId) {
            // Símbolo novo: limpa a busca (senão ele ficaria escondido) e já abre no formulário.
            state.search = '';
            shell.search.value = '';
            state.selectedId = outcome.symbolId;
            visit(outcome.symbolId);
            state.isEditing = true;
            focusRequest = { key: 'name', selectAll: true };
        } else if (tag.kind === 'deleted' && state.selectedId === tag.symbolId) {
            state.selectedId = tag.nextId && symbolById(tag.nextId) ? tag.nextId : null;
            state.isEditing = false;
            if (state.selectedId) {
                visit(state.selectedId);
            }
        } else if (tag.kind === 'editCancelled') {
            state.isEditing = false;
            // Cancelou um símbolo novo: ele sumiu, volta para o que estava aberto antes.
            if (!symbolById(state.selectedId) && symbolById(state.returnToId)) {
                state.selectedId = state.returnToId;
            }
        } else if (tag.kind === 'left' || tag.kind === 'reloaded') {
            state.isEditing = false;
        } else if (tag.kind === 'addedDescription' && typeof outcome.index === 'number') {
            focusRequest = { key: `${tag.field}:${outcome.index}` };
        } else if (tag.kind === 'addedSynonym') {
            focusRequest = { key: 'synonym' };
        }

        if (state.selectedId && !symbolById(state.selectedId)) {
            state.selectedId = null;
            state.isEditing = false;
        }

        cleanHistory();
        renderAll();

        if (tag.kind === 'left') {
            continueAfterLeaving(tag.then || {});
        }
    }

    /** O formulário foi fechado pela extensão: faz o que o usuário tinha pedido antes. */
    function continueAfterLeaving(then) {
        switch (then.kind) {
            case 'select':
                navigateTo(then.id);
                break;
            case 'back':
                goBack();
                break;
            case 'forward':
                goForward();
                break;
            case 'add':
                addSymbol();
                break;
        }
    }

    window.addEventListener('message', event => {
        const message = event.data;

        switch (message.type) {
            case 'model':
                applyModel(message);
                break;

            case 'validated':
                state.validation = new Map(message.analysis.symbols.map(symbol => [symbol.id, symbol.issues]));
                applyModel(message);
                break;

            case 'loadError':
                state.model = null;
                state.selectedId = null;
                state.loadError = message.message;
                renderAll();
                break;

            case 'renameCancelled': {
                const nameInput = shell.detail.querySelector('[data-key="name"]');
                const symbol = symbolById(message.symbolId);
                if (nameInput && symbol && state.selectedId === symbol.id) {
                    nameInput.value = symbol.name;
                }
                break;
            }

            case 'flush': {
                // A extensão vai gravar: entrega o que ainda está só na tela.
                const active = document.activeElement;
                if (active && active.dataset && active.dataset.key === 'synonym' && state.selectedId) {
                    commitSynonym(active, state.selectedId, true);
                }
                flushPending();
                post({ type: 'flushed', id: message.id });
                break;
            }
        }
    });

    document.addEventListener('keydown', event => {
        if (event.key === 'Escape') {
            hideMenu();
        } else if (event.altKey && event.key === 'ArrowLeft') {
            event.preventDefault();
            goBack();
        } else if (event.altKey && event.key === 'ArrowRight') {
            event.preventDefault();
            goForward();
        }
    });

    document.addEventListener('mousedown', event => {
        if (!shell.menu.hidden && !shell.menu.contains(event.target)) {
            hideMenu();
        }
    });

    window.addEventListener('blur', hideMenu);
    window.addEventListener('resize', drawWires);

    renderAll();
    post({ type: 'ready' });
})();
