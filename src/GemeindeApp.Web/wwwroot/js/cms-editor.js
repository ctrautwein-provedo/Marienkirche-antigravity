import {
    Editor,
    StarterKit,
    Underline,
    Link,
    Image,
    Placeholder,
    marked,
    TurndownService,
    gfm
} from '/lib/editor/tiptap-bundle.mjs';

const instances = new Map();

function createTurndown() {
    const td = new TurndownService({
        headingStyle: 'atx',
        hr: '---',
        bulletListMarker: '-',
        codeBlockStyle: 'fenced',
        emDelimiter: '*'
    });
    td.use(gfm);

    td.addRule('underline', {
        filter: ['u', 'ins'],
        replacement: (content) => (content.trim() ? `++${content}++` : '')
    });

    td.addRule('strikethrough', {
        filter: ['s', 'del', 'strike'],
        replacement: (content) => (content.trim() ? `~~${content}~~` : '')
    });

    return td;
}

const turndown = createTurndown();

function markdownToHtml(markdown) {
    if (!markdown || !markdown.trim()) {
        return '';
    }

    // Protect fenced & inline code before converting ++underline++ -> <u>...</u>
    const codePlaceholders = [];
    let protectedMd = markdown.replace(/(```[\s\S]*?```|`[^`\n]+`)/g, (m) => {
        const idx = codePlaceholders.length;
        codePlaceholders.push(m);
        return `@@CODE_BLOCK_${idx}@@`;
    });

    protectedMd = protectedMd.replace(/\+\+([^\s+][^\n+]*?[^\s+]|[^\s+])\+\+/g, '<u>$1</u>');

    protectedMd = protectedMd.replace(/@@CODE_BLOCK_(\d+)@@/g, (_, idx) => codePlaceholders[Number(idx)] ?? '');

    return marked.parse(protectedMd, { gfm: true, breaks: false });
}

function htmlToMarkdown(html) {
    if (!html || html === '<p></p>') {
        return '';
    }
    return turndown.turndown(html).trim();
}

function sanitizePastedHtml(rawHtml) {
    if (!rawHtml) return '';

    // Strip Office comments & style/script blocks early
    let cleaned = rawHtml
        .replace(/<!--[\s\S]*?-->/g, '')
        .replace(/<(style|script|meta|link|title|xml)[^>]*>[\s\S]*?<\/\1>/gi, '')
        .replace(/<\/?(?:o|w|m|v):[^>]*>/gi, '');

    const doc = new DOMParser().parseFromString(cleaned, 'text/html');
    const body = doc.body;

    // Unwrap Google Docs normal-weight <b> wrapper
    body.querySelectorAll('b').forEach((el) => {
        const style = (el.getAttribute('style') || '').toLowerCase();
        if (style.includes('font-weight:normal') || style.includes('font-weight: 400') || el.id.startsWith('docs-internal-guid')) {
            el.replaceWith(...el.childNodes);
        }
    });

    // Remove unsafe elements & Base64 data images (prevents SignalR overflow)
    body.querySelectorAll('script, iframe, object, embed, form, input, button, svg').forEach((el) => el.remove());
    body.querySelectorAll('img').forEach((img) => {
        const src = (img.getAttribute('src') || '').trim();
        if (!src || src.startsWith('data:') || src.startsWith('file:') || src.startsWith('javascript:')) {
            img.remove();
        }
    });

    // Strip inline styles, classes, ids, and event handlers
    body.querySelectorAll('*').forEach((el) => {
        for (const attr of [...el.attributes]) {
            const name = attr.name.toLowerCase();
            if (name === 'href') {
                const val = attr.value.trim();
                if (!/^(https?:\/\/|mailto:|tel:|\/|#)/i.test(val)) {
                    el.removeAttribute(attr.name);
                }
            } else if (name === 'src' || name === 'alt' || name === 'title') {
                // keep safe media attributes
            } else {
                el.removeAttribute(attr.name);
            }
        }
    });

    return body.innerHTML;
}

function updateToolbarState(rootEl, editor) {
    if (!rootEl || !editor) return;

    rootEl.querySelectorAll('[data-rte-cmd]').forEach((btn) => {
        const cmd = btn.getAttribute('data-rte-cmd');
        let active = false;
        switch (cmd) {
            case 'bold': active = editor.isActive('bold'); break;
            case 'italic': active = editor.isActive('italic'); break;
            case 'underline': active = editor.isActive('underline'); break;
            case 'strike': active = editor.isActive('strike'); break;
            case 'code': active = editor.isActive('code'); break;
            case 'codeBlock': active = editor.isActive('codeBlock'); break;
            case 'blockquote': active = editor.isActive('blockquote'); break;
            case 'bulletList': active = editor.isActive('bulletList'); break;
            case 'orderedList': active = editor.isActive('orderedList'); break;
            case 'link': active = editor.isActive('link'); break;
            case 'h1': active = editor.isActive('heading', { level: 1 }); break;
            case 'h2': active = editor.isActive('heading', { level: 2 }); break;
            case 'h3': active = editor.isActive('heading', { level: 3 }); break;
            case 'h4': active = editor.isActive('heading', { level: 4 }); break;
        }
        btn.classList.toggle('is-active', active);
        btn.setAttribute('aria-pressed', active ? 'true' : 'false');
    });

    const undoBtn = rootEl.querySelector('[data-rte-cmd="undo"]');
    const redoBtn = rootEl.querySelector('[data-rte-cmd="redo"]');
    if (undoBtn) undoBtn.disabled = !editor.can().undo();
    if (redoBtn) redoBtn.disabled = !editor.can().redo();
}

function updateBubbleMenu(rootEl, bubbleEl, editor) {
    if (!bubbleEl || !editor) return;

    const { from, to, empty } = editor.state.selection;
    if (empty || !editor.isFocused || editor.isActive('image')) {
        bubbleEl.classList.remove('is-visible');
        return;
    }

    try {
        const start = editor.view.coordsAtPos(from);
        const end = editor.view.coordsAtPos(to);
        const rootRect = rootEl.getBoundingClientRect();

        const centerX = ((start.left + end.right) / 2) - rootRect.left;
        const topY = Math.min(start.top, end.top) - rootRect.top - 46;

        bubbleEl.classList.add('is-visible');
        const bubbleWidth = bubbleEl.offsetWidth || 240;
        const clampedX = Math.max(8, Math.min(centerX - bubbleWidth / 2, rootRect.width - bubbleWidth - 8));
        const clampedY = Math.max(8, topY);

        bubbleEl.style.left = `${clampedX}px`;
        bubbleEl.style.top = `${clampedY}px`;
    } catch {
        bubbleEl.classList.remove('is-visible');
    }
}

export function initEditor(id, rootEl, initialMarkdown, placeholderText, dotNetRef) {
    destroyEditor(id);
    if (!rootEl) return;

    const contentEl = rootEl.querySelector('[data-rte-content]');
    const bubbleEl = rootEl.querySelector('[data-rte-bubble]');
    if (!contentEl) return;

    let debounceTimer = null;
    const state = {
        editor: null,
        rootEl,
        bubbleEl,
        dotNetRef,
        lastEmittedMarkdown: initialMarkdown || ''
    };

    const emitNow = () => {
        if (!state.editor) return;
        const md = htmlToMarkdown(state.editor.getHTML());
        if (md !== state.lastEmittedMarkdown) {
            state.lastEmittedMarkdown = md;
            dotNetRef.invokeMethodAsync('OnEditorMarkdownChanged', md).catch(() => {});
        }
    };

    const scheduleEmit = () => {
        if (debounceTimer) clearTimeout(debounceTimer);
        debounceTimer = setTimeout(emitNow, 280);
    };

    const editor = new Editor({
        element: contentEl,
        extensions: [
            StarterKit.configure({
                heading: { levels: [1, 2, 3, 4] }
            }),
            Underline,
            Link.configure({
                openOnClick: false,
                autolink: true,
                HTMLAttributes: {
                    rel: 'noopener noreferrer'
                }
            }),
            Image.configure({
                inline: false,
                allowBase64: false
            }),
            Placeholder.configure({
                placeholder: placeholderText || 'Text hier eingeben…'
            })
        ],
        content: markdownToHtml(initialMarkdown || ''),
        editorProps: {
            attributes: {
                class: 'cms-rte-prose',
                role: 'textbox',
                'aria-multiline': 'true',
                'aria-label': 'Texteditor'
            },
            transformPastedHTML: (html) => sanitizePastedHtml(html),
            handleKeyDown: (_view, event) => {
                if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
                    event.preventDefault();
                    dotNetRef.invokeMethodAsync('OpenLinkDialogFromJs', editor.getAttributes('link').href || '').catch(() => {});
                    return true;
                }
                if (event.key === 'Escape' && bubbleEl) {
                    bubbleEl.classList.remove('is-visible');
                }
                return false;
            }
        },
        onUpdate: () => {
            updateToolbarState(rootEl, editor);
            updateBubbleMenu(rootEl, bubbleEl, editor);
            scheduleEmit();
        },
        onSelectionUpdate: () => {
            updateToolbarState(rootEl, editor);
            updateBubbleMenu(rootEl, bubbleEl, editor);
        },
        onBlur: () => {
            setTimeout(() => {
                if (bubbleEl && !rootEl.contains(document.activeElement)) {
                    bubbleEl.classList.remove('is-visible');
                }
            }, 140);
            if (debounceTimer) clearTimeout(debounceTimer);
            emitNow();
        }
    });

    state.editor = editor;
    instances.set(id, state);
    updateToolbarState(rootEl, editor);
}

export function setMarkdown(id, markdown) {
    const state = instances.get(id);
    if (!state || !state.editor) return;
    const incoming = markdown || '';
    if (incoming === state.lastEmittedMarkdown) {
        return; // Prevent cursor jump during own typing cycle
    }
    state.lastEmittedMarkdown = incoming;
    state.editor.commands.setContent(markdownToHtml(incoming), false);
    updateToolbarState(state.rootEl, state.editor);
}

export function getMarkdown(id) {
    const state = instances.get(id);
    if (!state || !state.editor) return '';
    const md = htmlToMarkdown(state.editor.getHTML());
    state.lastEmittedMarkdown = md;
    return md;
}

export function execCommand(id, command) {
    const state = instances.get(id);
    if (!state || !state.editor) return;
    const chain = state.editor.chain().focus();

    switch (command) {
        case 'bold': chain.toggleBold().run(); break;
        case 'italic': chain.toggleItalic().run(); break;
        case 'underline': chain.toggleUnderline().run(); break;
        case 'strike': chain.toggleStrike().run(); break;
        case 'code': chain.toggleCode().run(); break;
        case 'codeBlock': chain.toggleCodeBlock().run(); break;
        case 'blockquote': chain.toggleBlockquote().run(); break;
        case 'bulletList': chain.toggleBulletList().run(); break;
        case 'orderedList': chain.toggleOrderedList().run(); break;
        case 'h1': chain.toggleHeading({ level: 1 }).run(); break;
        case 'h2': chain.toggleHeading({ level: 2 }).run(); break;
        case 'h3': chain.toggleHeading({ level: 3 }).run(); break;
        case 'h4': chain.toggleHeading({ level: 4 }).run(); break;
        case 'undo': chain.undo().run(); break;
        case 'redo': chain.redo().run(); break;
        case 'clearFormat': chain.unsetAllMarks().clearNodes().run(); break;
    }

    updateToolbarState(state.rootEl, state.editor);
    updateBubbleMenu(state.rootEl, state.bubbleEl, state.editor);
}

export function getActiveLinkHref(id) {
    const state = instances.get(id);
    if (!state || !state.editor) return '';
    return state.editor.getAttributes('link').href || '';
}

export function setLink(id, href) {
    const state = instances.get(id);
    if (!state || !state.editor) return;
    const trimmed = (href || '').trim();
    if (!trimmed) {
        state.editor.chain().focus().extendMarkRange('link').unsetLink().run();
    } else {
        state.editor.chain().focus().extendMarkRange('link').setLink({ href: trimmed }).run();
    }
    updateToolbarState(state.rootEl, state.editor);
}

export function insertImage(id, src, alt) {
    const state = instances.get(id);
    if (!state || !state.editor || !src) return;
    state.editor.chain().focus().setImage({ src, alt: alt || '' }).run();
    const md = htmlToMarkdown(state.editor.getHTML());
    state.lastEmittedMarkdown = md;
    state.dotNetRef.invokeMethodAsync('OnEditorMarkdownChanged', md).catch(() => {});
}

export function destroyEditor(id) {
    const state = instances.get(id);
    if (!state) return;
    try {
        state.editor?.destroy();
    } catch { }
    instances.delete(id);
}
