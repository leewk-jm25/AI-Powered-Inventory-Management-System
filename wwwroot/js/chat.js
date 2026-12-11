(function () {
    'use strict';

    const panel = document.getElementById('chatPanel');
    const openBtn = document.getElementById('chatOpen');
    if (!panel || !openBtn) return;

    const log = document.getElementById('chatLog');
    const form = document.getElementById('chatForm');
    const input = document.getElementById('chatInput');
    const sendBtn = document.getElementById('chatSend');
    const closeBtn = document.getElementById('chatClose');
    const clearBtn = document.getElementById('chatClear');
    const tokenInput = panel.querySelector('input[name="__RequestVerificationToken"]');

    const KEY = 'chat-history-' + (panel.dataset.user || '');
    const EXAMPLES = [
        'Which items are low on stock?',
        'How many units did we send out last month?',
        'What is our stock value by category?',
        'Which supplier has the longest lead time?'
    ];

    let messages = [];
    let busy = false;
    try { messages = JSON.parse(sessionStorage.getItem(KEY) || '[]'); } catch (e) { messages = []; }
    if (!Array.isArray(messages)) messages = [];

    function save() {
        try { sessionStorage.setItem(KEY, JSON.stringify(messages.slice(-40))); } catch (e) { /* storage unavailable */ }
    }

    function el(tag, cls, text) {
        const n = document.createElement(tag);
        if (cls) n.className = cls;
        if (text !== undefined) n.textContent = text;
        return n;
    }

    function prettify(name) {
        const t = String(name).replace(/_/g, ' ');
        return t.charAt(0).toUpperCase() + t.slice(1);
    }

    function buildTable(m) {
        const wrap = el('div', 'chat-table-wrap');
        const table = el('table', 'chat-table');
        const head = el('tr');
        m.columns.forEach(function (c) { head.appendChild(el('th', '', prettify(c))); });
        table.appendChild(el('thead')).appendChild(head);
        const body = el('tbody');
        m.rows.forEach(function (r) {
            const tr = el('tr');
            r.forEach(function (v) { tr.appendChild(el('td', '', v)); });
            body.appendChild(tr);
        });
        table.appendChild(body);
        wrap.appendChild(table);
        return wrap;
    }

    function buildMessage(m) {
        const box = el('div', 'chat-msg ' + (m.role === 'user' ? 'chat-user' : 'chat-bot') + (m.error ? ' chat-error' : ''));
        box.appendChild(el('div', 'chat-text', m.text || ''));
        if (m.columns && m.rows && m.rows.length) box.appendChild(buildTable(m));
        if (m.truncated) box.appendChild(el('div', 'chat-note', 'Only the first 50 rows are shown.'));
        if (m.sql) {
            const d = el('details', 'chat-sql');
            d.appendChild(el('summary', '', 'Show SQL'));
            d.appendChild(el('pre', '', m.sql));
            box.appendChild(d);
        }
        if (m.link && m.link.url) {
            const a = el('a', 'chat-link', m.link.label || 'Open page');
            a.href = m.link.url;
            box.appendChild(a);
        }
        return box;
    }

    function render() {
        log.textContent = '';
        if (messages.length === 0) {
            const intro = el('div', 'chat-intro');
            intro.appendChild(el('p', '', 'Ask me about your stock, items, suppliers and stock movements. For example:'));
            EXAMPLES.forEach(function (q) {
                const b = el('button', 'chat-chip', q);
                b.type = 'button';
                b.addEventListener('click', function () { send(q); });
                intro.appendChild(b);
            });
            log.appendChild(intro);
        }
        messages.forEach(function (m) { log.appendChild(buildMessage(m)); });
        if (busy) log.appendChild(el('div', 'chat-msg chat-bot chat-pending', 'Thinking...'));
        log.scrollTop = log.scrollHeight;
    }

    function setBusy(v) {
        busy = v;
        sendBtn.disabled = v;
        input.disabled = v;
        render();
        if (!v && !panel.hidden) input.focus();
    }

    async function send(question) {
        question = (question || '').trim();
        if (!question || busy) return;

        const history = messages.filter(function (m) { return !m.error; })
            .slice(-6).map(function (m) { return { role: m.role, text: m.text }; });
        messages.push({ role: 'user', text: question });
        save();
        input.value = '';
        resize();
        setBusy(true);

        try {
            const ctl = new AbortController();
            const timer = setTimeout(function () { ctl.abort(); }, 150000);
            const r = await fetch('/Chat/Ask', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': tokenInput ? tokenInput.value : '' },
                body: JSON.stringify({ question: question, history: history }),
                signal: ctl.signal
            });
            clearTimeout(timer);
            if (!r.ok || (r.headers.get('content-type') || '').indexOf('json') < 0) throw new Error('status ' + r.status);
            const d = await r.json();
            messages.push({
                role: 'assistant', text: d.text, columns: d.columns, rows: d.rows,
                truncated: d.truncated, sql: d.sql, link: d.link, error: d.isError
            });
        } catch (e) {
            messages.push({ role: 'assistant', text: "Sorry, that didn't work. Check your connection and try again.", error: true });
        }
        save();
        setBusy(false);
    }

    function resize() {
        input.style.height = 'auto';
        input.style.height = Math.min(input.scrollHeight, 120) + 'px';
    }

    function open() {
        panel.hidden = false;
        openBtn.setAttribute('aria-expanded', 'true');
        render();
        input.focus();
    }

    function close() {
        panel.hidden = true;
        openBtn.setAttribute('aria-expanded', 'false');
        openBtn.focus();
    }

    openBtn.addEventListener('click', function () { if (panel.hidden) open(); else close(); });
    closeBtn.addEventListener('click', close);
    clearBtn.addEventListener('click', function () {
        if (busy) return;
        messages = [];
        save();
        render();
        input.focus();
    });
    document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && !panel.hidden) close(); });
    form.addEventListener('submit', function (e) { e.preventDefault(); send(input.value); });
    input.addEventListener('input', resize);
    input.addEventListener('keydown', function (e) {
        if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); send(input.value); }
    });
    document.querySelectorAll('form[action="/Account/Logout"]').forEach(function (f) {
        f.addEventListener('submit', function () { try { sessionStorage.removeItem(KEY); } catch (e) { /* ignore */ } });
    });
})();
