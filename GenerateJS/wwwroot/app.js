'use strict';

const $ = (s, r = document) => r.querySelector(s);
const wait = ms => new Promise(r => setTimeout(r, ms));

function h(tag, attrs, ...kids) {
    const el = document.createElement(tag);
    for (const [k, v] of Object.entries(attrs || {})) {
        if (v === null || v === undefined || v === false) continue;
        if (k === 'class') el.className = v;
        else if (k === 'text') el.textContent = v;
        else if (k.startsWith('on') && typeof v === 'function') el.addEventListener(k.slice(2), v);
        else if (v === true) el.setAttribute(k, '');
        else el.setAttribute(k, v);
    }
    const add = k => {
        if (Array.isArray(k)) k.forEach(add);
        else if (k instanceof Node) el.appendChild(k);
        else if (k !== null && k !== undefined && k !== false) el.appendChild(document.createTextNode(String(k)));
    };
    kids.forEach(add);
    return el;
}

for (const m of ['append', 'prepend', 'replaceChildren']) {
    const orig = Element.prototype[m];
    Element.prototype[m] = function (...a) {
        return orig.apply(this, a.flat().filter(x => x !== null && x !== undefined && x !== false));
    };
}

const ICONS = {
    play: '<polygon points="6 4 20 12 6 20 6 4"/>',
    plug: '<path d="M9 2v6M15 2v6M7 8h10v4a5 5 0 0 1-10 0V8zM12 17v5"/>',
    shield: '<path d="M12 3 5 6v6c0 4.5 3 7.5 7 9 4-1.5 7-4.5 7-9V6z"/><path d="m9 12 2 2 4-4"/>',
    layout: '<rect x="3" y="3" width="18" height="18" rx="2"/><path d="M3 9h18M9 21V9"/>',
    history: '<path d="M3 12a9 9 0 1 0 3-6.7L3 8"/><path d="M3 3v5h5M12 7v5l3 2"/>',
    plus: '<path d="M12 5v14M5 12h14"/>',
    trash: '<path d="M3 6h18M8 6V4h8v2M6 6l1 14h10l1-14"/>',
    edit: '<path d="M12 20h9M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z"/>',
    check: '<path d="M20 6 9 17l-5-5"/>',
    x: '<path d="M18 6 6 18M6 6l12 12"/>',
    folder: '<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>',
    copy: '<rect x="9" y="9" width="12" height="12" rx="2"/><path d="M5 15V5a2 2 0 0 1 2-2h8"/>',
    key: '<circle cx="7.5" cy="15.5" r="4.5"/><path d="m10.7 12.3 9.3-9.3M16 7l3 3M14 9l2 2"/>',
    refresh: '<path d="M21 12a9 9 0 1 1-3-6.7L21 8"/><path d="M21 3v5h-5"/>',
    db: '<ellipse cx="12" cy="5" rx="8" ry="3"/><path d="M4 5v6c0 1.7 3.6 3 8 3s8-1.3 8-3V5M4 11v6c0 1.7 3.6 3 8 3s8-1.3 8-3v-6"/>',
    file: '<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><path d="M14 3v5h5"/>',
    alert: '<path d="M12 3 2 20h20z"/><path d="M12 10v4M12 17h.01"/>',
    info: '<circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/>',
    eye: '<path d="M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
    stop: '<rect x="6" y="6" width="12" height="12" rx="1"/>',
    upload: '<path d="M12 15V3M7 8l5-5 5 5M5 21h14"/>',
    code: '<path d="m16 18 6-6-6-6M8 6l-6 6 6 6"/>',
    save: '<path d="M5 3h11l4 4v14H5z"/><path d="M8 3v6h8V3M8 21v-7h8v7"/>',
    star: '<path d="m12 2.5 2.9 6 6.6.9-4.8 4.6 1.2 6.5L12 17.4l-5.9 3.1 1.2-6.5L2.5 9.4l6.6-.9z"/>',
    search: '<circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/>',
    user: '<circle cx="12" cy="8" r="4"/><path d="M4 21c0-4 3.6-7 8-7s8 3 8 7"/>',
};

function icon(name, cls = '') {
    const s = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
    s.setAttribute('viewBox', '0 0 24 24');
    s.setAttribute('class', ('i ' + cls).trim());
    s.setAttribute('aria-hidden', 'true');
    s.innerHTML = ICONS[name] || '';
    return s;
}

const esc = s => String(s).replace(/[&<>"]/g, c => ({
    '&': '&amp;',
    '<': '&lt;',
    '>': '&gt;',
    '"': '&quot;'
}[c]));

function highlightJson(text) {
    const re = /("(?:\\.|[^"\\])*")(\s*:)?|\b(true|false)\b|\bnull\b|-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?/g;
    let out = '',
        last = 0,
        m;
    while ((m = re.exec(text))) {
        out += esc(text.slice(last, m.index));
        if (m[1] !== undefined) out += m[2] ? `<span class="tk-k">${esc(m[1])}</span>${esc(m[2])}` : `<span class="tk-s">${esc(m[1])}</span>`;
        else if (m[3]) out += `<span class="tk-b">${m[3]}</span>`;
        else if (m[0] === 'null') out += '<span class="tk-z">null</span>';
        else out += `<span class="tk-n">${m[0]}</span>`;
        last = re.lastIndex;
    }
    return out + esc(text.slice(last));
}

function sqlCortar(texto, re) {
    const partes = [];
    let nivel = 0, aspas = false, ini = 0;
    for (let i = 0; i < texto.length; i++) {
        const c = texto[i];
        if (c === "'") aspas = !aspas;
        if (aspas) continue;
        if (c === '(' || c === '[') nivel++;
        else if (c === ')' || c === ']') nivel--;
        else if (nivel === 0) {
            const m = re.exec(texto.slice(i));
            if (m && m[0].length) {
                partes.push(texto.slice(ini, i));
                ini = i + m[0].length;
                i = ini - 1;
            }
        }
    }
    partes.push(texto.slice(ini));
    return partes;
}

function sqlEmLinhas(sql) {
    const cab = /^SELECT\s+((?:DISTINCT\s+)?(?:(?:TOP\s*\(?\d+\)?|FIRST\s+\d+)\s+)?(?:DISTINCT\s+)?)/i.exec(sql);
    if (!cab) return sql;
    const [colunas, ...resto] = sqlCortar(sql.slice(cab[0].length), /^\s+(?=FROM\b)/i);
    const linhas = [('SELECT ' + cab[1]).trim()];
    const lista = sqlCortar(colunas, /^,\s*/);
    lista.forEach((c, i) => linhas.push('    ' + c.trim() + (i < lista.length - 1 ? ',' : '')));
    const clausulas = sqlCortar(resto.join(' '), /^\s+(?=(?:WHERE|GROUP BY|ORDER BY|LIMIT|FETCH FIRST)\b)/i);
    clausulas.forEach(cl => {
        if (/^WHERE\b/i.test(cl)) {
            const cond = sqlCortar(cl, /^\s+(?=(?:AND|OR)\s)/i);
            linhas.push(cond[0].trim());
            cond.slice(1).forEach(x => linhas.push('    ' + x.trim()));
        } else linhas.push(cl.trim());
    });
    return linhas.join('\n');
}

function formatarSql(sql) {
    let t = String(sql || '');
    if (prefs.sqlFormato === 'linhas') t = sqlEmLinhas(t);
    const caixa = prefs.sqlCaixa || 'normal';
    if (caixa === 'normal') return t;
    return t.split(/('(?:''|[^'])*')/).map((p, i) => i % 2 ? p : (caixa === 'upper' ? p.toUpperCase() : p.toLowerCase())).join('');
}

function highlightSql(text) {
    const re = /('(?:''|[^'])*')|(\b(?:SELECT|DISTINCT|FROM|WHERE|ORDER BY|GROUP BY|ASC|DESC|AND|OR|TOP|LIMIT|FETCH FIRST|ROWS ONLY|FIRST|COUNT|LIKE|IS NOT NULL|IS NULL|AS)\b)|(@p\d+|:p\d+|\?)/gi;
    let out = '',
        last = 0,
        m;
    while ((m = re.exec(text))) {
        out += esc(text.slice(last, m.index));
        if (m[1]) out += `<span class="tk-s">${esc(m[1])}</span>`;
        else if (m[2]) out += `<span class="tk-k">${esc(m[2])}</span>`;
        else out += `<span class="tk-n">${esc(m[3])}</span>`;
        last = re.lastIndex;
    }
    return out + esc(text.slice(last));
}

function fmtMs(ms) {
    return ms < 1000 ? `${ms} ms` : `${(ms / 1000).toFixed(1)} s`;
}

function fmtBytes(b) {
    return b < 1024 ? `${b} B` : b < 1048576 ? `${(b / 1024).toFixed(1)} KB` : `${(b / 1048576).toFixed(1)} MB`;
}

function fmtDate(iso) {
    try {
        return new Date(iso).toLocaleString('pt-BR');
    } catch {
        return iso;
    }
}
const nf = n => Number(n).toLocaleString('pt-BR');

function toast(msg, kind = '') {
    const box = $('#toasts');
    if ([...box.children].some(c => c.dataset.msg === msg)) return;
    const t = h('div', {
        'data-msg': msg,
        class: 'toast ' + kind
    }, icon(kind === 'err' ? 'alert' : kind === 'ok' ? 'check' : 'info'), h('div', {
        text: msg
    }));
    box.appendChild(t);
    try {
        if (box.showPopover) {
            if (!box.hasAttribute('popover')) box.setAttribute('popover', 'manual');
            if (box.matches(':popover-open')) box.hidePopover();
            box.showPopover();
        }
    } catch (e) { }
    setTimeout(() => t.remove(), kind === 'err' ? 8000 : 4200);
}

function askConfirm(title, message, okLabel = 'Confirmar') {
    return new Promise(resolve => {
        const dlg = h('dialog', {
            style: 'width:min(440px,92vw)'
        },
            h('div', {
                class: 'dlg-head'
            }, h('h2', {
                text: title
            })),
            h('div', {
                class: 'dlg-body'
            }, h('p', {
                class: 'muted',
                text: message
            })),
            h('div', {
                class: 'dlg-foot'
            }, h('span', {
                class: 'spacer'
            }),
                h('button', {
                    class: 'btn',
                    text: 'Cancelar',
                    onclick: () => dlg.close('no')
                }),
                h('button', {
                    class: 'btn danger',
                    text: okLabel,
                    onclick: () => dlg.close('yes')
                })));
        dlg.addEventListener('close', () => {
            resolve(dlg.returnValue === 'yes');
            dlg.remove();
        });
        document.body.appendChild(dlg);
        dlg.showModal();
    });
}

const listeners = {};
const on = (ev, fn) => (listeners[ev] = listeners[ev] || []).push(fn);
const emit = (ev, data) => (listeners[ev] || []).forEach(f => f(data));

function realBridge() {
    const wv = window.chrome.webview;
    let seq = 0;
    const pending = new Map();
    wv.addEventListener('message', e => {
        const m = e.data;
        if (m.event) return emit(m.event, m.data);
        const p = pending.get(m.id);
        if (!p) return;
        pending.delete(m.id);
        m.ok ? p.res(m.data) : p.rej(new Error(m.error));
    });
    return {
        call: (cmd, args = {}) => new Promise((res, rej) => {
            const id = ++seq;
            pending.set(id, {
                res,
                rej
            });
            wv.postMessage({
                id,
                cmd,
                args
            });
        })
    };
}

let bridge;
const call = (cmd, args) => bridge.call(cmd, args);

const prefs = (() => {
    let p = {};
    try {
        p = JSON.parse(localStorage.getItem('gjs.prefs') || '{}');
    } catch { }
    return new Proxy(p, {
        set(t, k, v) {
            t[k] = v;
            try {
                localStorage.setItem('gjs.prefs', JSON.stringify(t));
            } catch { }
            return true;
        }
    });
})();

const S = {
    view: 'gerar',
    info: {},
    providers: [],
    profiles: [],
    layouts: [],
    history: [],
    perfil: { nome: '', cns: '', responsavel: '', cargo: '', contato: '', atualizadoEm: '', completo: false, maquina: '' },
    status: {},
    layoutId: null,
    layoutDetail: null,
    layoutTab: 'colunas',
};

const G = {
    filters: [],
    crit: { distinct: false, orderBy: [], groupBy: [], limit: '' },
    tables: [],
    tab: 'consulta',
    preview: null,
    runId: null,
    running: false,
    logs: [],
    lastResult: null,
};

const VIEWS = {
    gerar: ['Gerar JSON', 'Leia a fonte de dados, aplique o layout XML e gere o arquivo do DOI.', 'play'],
    conexoes: ['Conexões', 'Fontes de dados cadastradas: bancos, CSV, TXT e Excel. As senhas ficam criptografadas neste computador.', 'plug'],
    layouts: ['Layouts', 'Mapeamentos XML que definem as colunas lidas e a estrutura do JSON.', 'layout'],
    historico: ['Histórico', 'Últimas execuções.', 'history'],
    conta: ['Conta', 'Dados do cadastro, licença, vigência e modelos contratados.', 'user'],
};

const PROV_ABBR = {
    sqlserver: 'SQL',
    postgres: 'PG',
    mysql: 'MY',
    oracle: 'ORA',
    firebird: 'FB',
    sqlite: 'LITE',
    access: 'ACC',
    csv: 'CSV',
    txt: 'TXT',
    excel: 'XLS'
};
const abbrOf = p => PROV_ABBR[p.key] || p.abbr || String(p.key || 'DB').slice(0, 3).toUpperCase();
const catOf = p => p.category || 'Outros';
const providerByKey = k => S.providers.find(p => p.key === k);
const provName = k => (providerByKey(k) || {}).name || k;
const profileById = id => S.profiles.find(p => p.id === id);
const layoutById = id => S.layouts.find(l => l.id === id);

function buildNav() {
    document.querySelectorAll('.nav').forEach(b => {
        const v = b.dataset.view;
        b.replaceChildren(icon(VIEWS[v][2]), h('span', {
            text: VIEWS[v][0]
        }),
            v === 'conexoes' && S.profiles.length ? h('span', {
                class: 'badge',
                text: String(S.profiles.length)
            }) : null,
            v === 'layouts' && S.layouts.length ? h('span', {
                class: 'badge',
                text: String(S.layouts.length)
            }) : null);
        b.onclick = () => go(v);
    });
}

function go(view) {
    S.view = view;
    document.querySelectorAll('.nav').forEach(b => b.classList.toggle('active', b.dataset.view === view));
    document.querySelectorAll('.view').forEach(v => v.classList.toggle('active', v.id === 'view-' + view));
    $('#title').textContent = VIEWS[view][0];
    $('#subtitle').textContent = VIEWS[view][1];
    const ta = $('#topActions');
    ta.replaceChildren();
    if (view === 'conexoes') ta.append(h('button', {
        class: 'btn primary',
        onclick: () => openConnDialog()
    }, icon('plus'), 'Nova conexão'));
    if (view === 'layouts') ta.append(
        h('button', {
            class: 'btn',
            onclick: reloadLayouts
        }, icon('refresh'), 'Recarregar'),
        h('button', {
            class: 'btn primary',
            onclick: importLayout
        }, icon('upload'), 'Importar XML'));
    if (view === 'historico') ta.append(h('button', {
        class: 'btn danger',
        onclick: clearHistory
    }, icon('trash'), 'Limpar'));
    if (view === 'conta') ta.append(h('button', {
        class: 'btn primary',
        onclick: importLicense
    }, icon('save'), 'Importar licença'));
    renderAccountChip();
    if (view === 'conta') renderConta();
    if (view === 'historico') loadHistory();
}

function applyTheme(name) {
    document.documentElement.dataset.theme = name;
    prefs.theme = name;
    const selTema = $('#theme');
    if (selTema) selTema.value = name;
    const cs = getComputedStyle(document.documentElement);
    const caption = cs.getPropertyValue('--header').trim();
    call('ui.theme', {
        dark: cs.getPropertyValue('--scheme').trim() === 'dark',
        caption
    }).catch(() => { });
}

function buildGerar() {
    const root = $('#view-gerar');
    G.el = {};
    const e = G.el;

    e.profile = h('select', {
        id: 'selProfile',
        hidden: true,
        onchange: () => {
            prefs.profileId = e.profile.value;
            G.tables = [];
            refreshTableList();
            renderProfileBox();
            updateGerarMeta();
        }
    });
    e.profileBox = h('div', {
        class: 'conn-pick'
    });
    e.layout = h('select', {
        id: 'selLayout',
        onchange: () => {
            prefs.layoutId = e.layout.value;
            carregarFiltros(e.layout.value);
            updateGerarMeta();
            refreshFilterColumns();
        }
    });
    e.table = h('input', {
        type: 'text',
        id: 'inpTable',
        list: 'dlTables',
        placeholder: 'Padrão do layout',
        onchange: () => {
            prefs.table = e.table.value;
        }
    });
    e.tableList = h('datalist', {
        id: 'dlTables'
    });
    e.btnTables = h('button', {
        class: 'btn icon',
        title: 'Carregar tabelas / planilhas da fonte',
        onclick: loadTables
    }, icon('refresh'));
    e.meta = h('div', {
        class: 'metaline'
    });
    e.banner = h('div');
    e.filters = h('div');
    e.crit = h('div', { class: 'crit' });
    e.pos = h('div');
    e.folder = h('input', {
        type: 'text',
        placeholder: 'Pasta onde os arquivos serão gravados',
        onchange: () => {
            prefs.folder = e.folder.value;
        }
    });
    e.folderRow = h('div', {
        class: 'field'
    },
        h('label', {
            text: 'Pasta de destino'
        }),
        h('div', {
            class: 'row'
        }, h('div', {
            class: 'grow'
        }, e.folder), h('button', {
            class: 'btn',
            onclick: pickFolder
        }, icon('folder'), 'Escolher')));
    e.fileName = h('input', {
        type: 'text',
        onchange: () => {
            prefs.fileName = e.fileName.value;
        }
    });
    e.maxPer = h('input', {
        type: 'number',
        min: '0',
        placeholder: '0 = tudo em um arquivo',
        onchange: () => {
            prefs.maxPer = e.maxPer.value;
        }
    });
    e.emptyNull = h('input', {
        type: 'checkbox',
        onchange: () => {
            prefs.emptyNull = e.emptyNull.checked;
        }
    });
    e.fileFields = h('div', {},
        h('div', {
            class: 'grid2'
        },
            h('div', {
                class: 'field'
            }, h('label', {
                text: 'Nome do arquivo'
            }), e.fileName, h('span', {
                class: 'hint',
                text: 'Tokens: {layout} {date} {time}'
            })),
            h('div', {
                class: 'field'
            }, h('label', {
                text: 'Máx. registros por arquivo'
            }), e.maxPer)));
    e.modeSeg = h('div', {
        class: 'seg block'
    },
        h('button', {
            'data-m': 'files',
            onclick: () => setMode('files')
        }, icon('file', 'sm'), 'Arquivos'),
        h('button', {
            'data-m': 'virtual',
            onclick: () => setMode('virtual')
        }, icon('code', 'sm'), 'Virtual (memória)'));

    const left = h('div', {
        class: 'sticky'
    },
        h('div', {
            class: 'card'
        },
            h('h3', {}, h('span', {
                class: 'n',
                text: '1'
            }), 'Origem'),
            h('div', {
                class: 'field'
            }, h('label', {
                text: 'Conexão'
            }), e.profileBox, e.profile),
            h('div', {
                class: 'field'
            }, h('label', {
                text: 'Layout'
            }), e.layout)),
        h('div', {
            class: 'card'
        },
            h('h3', {}, h('span', {
                class: 'n',
                text: '2'
            }), 'Critérios'),
            e.filters,
            h('button', {
                class: 'btn sm',
                onclick: () => {
                    G.filters.push({
                        column: '',
                        operator: 'eq',
                        value: '',
                        logic: 'and'
                    });
                    salvarFiltros();
                    renderFilters();
                }
            }, icon('plus', 'sm'), 'Adicionar filtro'),
            e.crit),
        h('div', {
            class: 'card'
        },
            h('h3', {}, h('span', {
                class: 'n',
                text: '3'
            }), 'Saída'),
            h('div', {
                class: 'field'
            }, e.modeSeg),
            e.folderRow, e.fileFields,
            h('label', {
                class: 'check',
                style: 'margin-top:12px'
            }, e.emptyNull,
                h('span', {}, 'Arrays sem filhos como null', h('small', {
                    text: 'Igual ao Extractor original. Desmarque para gravar [].'
                })))),
        h('div', {
            class: 'card'
        },
            h('h3', {}, h('span', {
                class: 'n',
                text: '4'
            }), 'Depois de gerar'),
            e.pos));

    e.tabs = h('div', {
        class: 'tabs'
    });
    e.panel = h('div');
    const right = h('div', {}, e.banner, e.tabs, e.panel);

    e.status = h('span', {
        text: 'Pronto.'
    });
    e.spin = h('span', {
        class: 'spinner',
        style: 'display:none'
    });
    e.btnPreview = h('button', {
        class: 'btn',
        onclick: doPreview
    }, icon('eye'), 'Pré-visualizar');
    e.btnRun = h('button', {
        class: 'btn primary',
        onclick: doRun
    }, icon('play'), 'Gerar JSON');
    e.btnCancel = h('button', {
        class: 'btn danger',
        style: 'display:none',
        onclick: doCancel
    }, icon('stop'), 'Cancelar');
    const bar = h('div', {
        class: 'actionbar'
    }, h('div', {
        class: 'status'
    }, e.spin, e.status), e.btnPreview, e.btnCancel, e.btnRun);

    root.replaceChildren(h('div', {
        class: 'split'
    }, left, right), bar);

    e.fileName.value = prefs.fileName || '{layout}_{date}_{time}';
    e.maxPer.value = prefs.maxPer || '';
    e.folder.value = prefs.folder || S.info.defaultOutput || '';
    e.emptyNull.checked = prefs.emptyNull !== false;
    e.table.value = '';
    setMode(prefs.mode || 'files');
    renderGerarTabs();
}

function setMode(m) {
    prefs.mode = m;
    G.mode = m;
    G.el.modeSeg.querySelectorAll('button').forEach(b => b.classList.toggle('on', b.dataset.m === m));
    G.el.folderRow.style.display = m === 'files' ? '' : 'none';
    G.el.fileFields.style.display = m === 'files' ? '' : 'none';
    renderPos();
}

function posBloqueio() {
    if (G.mode !== 'files') return 'Disponível ao gravar arquivos (modo Arquivos).';
    const p = profileById(G.el.profile.value);
    const prov = p && providerByKey(p.providerKey);
    if (prov && prov.category !== 'Banco de dados') return 'Disponível apenas para bancos de dados.';
    if (G.crit.distinct || G.crit.groupBy.some(Boolean)) return 'Indisponível com “Somente valores distintos” ou “Agrupar por”.';
    return '';
}

function posEfetivo() {
    const pos = prefs.pos || {};
    const bloqueio = posBloqueio();
    return {
        source: bloqueio ? 'none' : (pos.source || 'none'),
        key: pos.key || '',
        files: G.mode === 'files' ? (pos.files || 'keep') : 'keep',
        days: parseInt(pos.days || '30', 10) || 30
    };
}

function renderPos() {
    const box = G.el && G.el.pos;
    if (!box) return;
    box.replaceChildren();
    const bloqueio = posBloqueio();
    const pos = { source: 'none', key: '', files: 'keep', days: '30', ...(prefs.pos || {}) };
    const salvar = () => { prefs.pos = { ...pos }; renderPos(); };
    const campo = (rotulo, ...filhos) => h('div', { class: 'field' }, h('label', { text: rotulo }), ...filhos);
    const opcoes = (itens, valor, aoMudar, desativado) => {
        const sel = h('select', { disabled: !!desativado, onchange: () => aoMudar(sel.value) },
            ...itens.map(([v, t]) => h('option', { value: v, text: t })));
        sel.value = valor;
        return sel;
    };

    box.append(campo('Registros de origem',
        opcoes([
            ['none', 'Não alterar'],
            ['mark', 'Marcar como gerados e não repetir'],
            ['delete', 'Excluir do banco depois de gerar']
        ], bloqueio ? 'none' : pos.source, v => { pos.source = v; salvar(); }, !!bloqueio)));
    if (bloqueio) box.append(h('p', { class: 'hint', style: 'margin:-6px 0 10px', text: bloqueio }));

    if (!bloqueio && pos.source !== 'none') {
        const cols = layoutColumnNames();
        const chave = h('select', { onchange: () => { pos.key = chave.value; salvar(); } },
            h('option', { value: '', text: 'Escolha a coluna…' }),
            ...cols.map(c => h('option', { value: c, text: c })));
        chave.value = cols.includes(pos.key) ? pos.key : '';
        box.append(campo('Coluna que identifica o registro', chave));
        box.append(h('p', { class: 'hint', style: 'margin:-6px 0 10px', text: 'Use uma coluna que não se repita (ex.: protocolo ou matrícula única).' }));
        if (pos.source === 'mark') {
            box.append(h('p', { class: 'hint', style: 'margin:0 0 10px', text: 'Os registros gerados ficam anotados neste computador e são ignorados nas próximas gerações. O banco não é alterado.' }),
                h('button', {
                    class: 'btn sm',
                    onclick: async () => {
                        if (!G.el.profile.value || !G.el.layout.value) return toast('Selecione conexão e layout.', 'err');
                        if (!window.confirm('Esquecer todos os registros já marcados deste layout? Eles voltarão a ser gerados.')) return;
                        try {
                            await call('generated.clear', { profileId: G.el.profile.value, layoutId: G.el.layout.value });
                            toast('Controle limpo.', 'ok');
                        } catch (err) { toast(err.message, 'err'); }
                    }
                }, icon('x', 'sm'), 'Limpar registros marcados'));
        }
        if (pos.source === 'delete') {
            box.append(h('div', { class: 'banner warn', style: 'margin-bottom:10px' }, icon('alert'),
                h('div', { text: 'Os registros gerados serão EXCLUÍDOS da tabela depois que os arquivos forem gravados. Não dá para desfazer. Se algo falhar, nada é excluído.' })));
        }
    }

    if (G.mode === 'files') {
        box.append(campo('Arquivos gerados',
            opcoes([
                ['keep', 'Manter'],
                ['open', 'Abrir a pasta ao concluir'],
                ['purge', 'Excluir os gerados há muito tempo']
            ], pos.files, v => { pos.files = v; salvar(); })));
        if (pos.files === 'purge') {
            const dias = h('input', {
                type: 'number', min: '1', value: pos.days,
                oninput: () => { pos.days = dias.value; prefs.pos = { ...pos }; }
            });
            box.append(campo('Excluir arquivos gerados há mais de (dias)', dias),
                h('p', { class: 'hint', style: 'margin:-6px 0 0', text: 'Só apaga arquivos .json criados por este aplicativo (os do Histórico).' }));
        }
    }
}

function refreshGerarSelects() {
    const e = G.el;
    if (!e.profile) return;
    e.profile.replaceChildren(
        h('option', {
            value: '',
            text: S.profiles.length ? 'Selecione uma conexão…' : 'Nenhuma conexão cadastrada'
        }),
        ...S.profiles.map(p => h('option', {
            value: p.id,
            text: `${p.name} — ${provName(p.providerKey)}`
        })));
    e.layout.replaceChildren(
        h('option', {
            value: '',
            text: S.layouts.length ? 'Selecione um layout…' : 'Nenhum layout encontrado'
        }),
        ...S.layouts.map(l => h('option', {
            value: l.id,
            text: `${l.name} (${l.id})`
        })));
    const padrao = S.profiles.find(p => p.isDefault);
    if (padrao) e.profile.value = padrao.id;
    else if (S.profiles.length === 1) e.profile.value = S.profiles[0].id;
    else e.profile.value = '';
    renderProfileBox();
    if (layoutById(prefs.layoutId)) e.layout.value = prefs.layoutId;
    else if (S.layouts.length === 1) e.layout.value = S.layouts[0].id;
    carregarFiltros(e.layout.value);
    updateGerarMeta();
    renderFilters();
}

function renderProfileBox() {
    const box = G.el.profileBox;
    if (!box) return;
    const p = profileById(G.el.profile.value);
    const irParaConexoes = txt => h('button', {
        class: 'btn sm',
        onclick: () => go('conexoes')
    }, icon('plug', 'sm'), txt);
    box.classList.toggle('warn', !p);
    if (p) {
        const prov = providerByKey(p.providerKey) || { key: p.providerKey };
        box.replaceChildren(
            h('div', { class: 'pv sm', text: abbrOf(prov) }),
            h('div', { class: 'txt' },
                h('b', { text: p.name, title: p.name }),
                h('div', { class: 'sub', text: `${provName(p.providerKey)} · ${p.summary || '—'}`, title: p.summary })),
            irParaConexoes('Alterar'));
        return;
    }
    box.replaceChildren(
        h('div', { class: 'txt' },
            h('b', { text: S.profiles.length ? 'Nenhuma conexão padrão' : 'Nenhuma conexão cadastrada' }),
            h('div', {
                class: 'sub',
                text: S.profiles.length
                    ? 'Marque a estrela (★) de uma conexão em Conexões.'
                    : 'Cadastre uma fonte de dados em Conexões.'
            })),
        irParaConexoes(S.profiles.length ? 'Escolher' : 'Cadastrar'));
}

function currentLayoutSummary() {
    return layoutById(G.el.layout.value);
}

function updateGerarMeta() {
    const e = G.el,
        l = currentLayoutSummary(),
        p = profileById(e.profile.value);
    e.meta.replaceChildren();
    e.banner.replaceChildren();
    if (l) {
        e.table.placeholder = l.table || 'Padrão do layout';
        e.meta.append(
            h('span', {
                class: 'chip'
            }, icon('db', 'sm'), l.table),
            h('span', {
                class: 'chip',
                text: `${l.columns} colunas`
            }),
            l.errors ? h('span', {
                class: 'badge err',
                text: `${l.errors} erro(s)`
            }) : null,
            l.warnings ? h('span', {
                class: 'badge warn',
                text: `${l.warnings} aviso(s)`
            }) : null);
        if (l.errors) e.banner.append(h('div', {
            class: 'banner err'
        }, icon('alert'),
            h('div', {}, h('b', {
                text: 'Este layout tem erros de validação.'
            }), 'A geração fica bloqueada até corrigir o XML. Veja os detalhes em Layouts → Validação.')));
        else if (l.warnings) e.banner.append(h('div', {
            class: 'banner warn'
        }, icon('alert'),
            h('div', {}, h('b', {
                text: `${l.warnings} aviso(s) no layout.`
            }), 'A geração é permitida, mas vale conferir em Layouts → Validação (ex.: campos com valor fixo parecido com nome de coluna).')));
    }
    if (p) e.meta.append(h('span', {
        class: 'chip'
    }, icon('plug', 'sm'), provName(p.providerKey)));
}

function refreshTableList() {
    G.el.tableList.replaceChildren(...G.tables.map(t => h('option', {
        value: t
    })));
}

async function loadTables() {
    const pid = G.el.profile.value;
    if (!pid) return toast('Selecione uma conexão primeiro.', 'err');
    setBusy(true, 'Lendo tabelas…');
    try {
        G.tables = await call('schema.tables', {
            profileId: pid
        });
        refreshTableList();
        toast(`${G.tables.length} item(ns) carregado(s). Digite no campo para filtrar.`, 'ok');
        G.el.table.focus();
    } catch (err) {
        toast(err.message, 'err');
    }
    setBusy(false);
}

async function pickFolder() {
    const p = await call('dialog.folder', {
        path: G.el.folder.value
    });
    if (p) {
        G.el.folder.value = p;
        prefs.folder = p;
    }
}

const OPS = [
    ['eq', '='],
    ['ne', '≠'],
    ['gt', '>'],
    ['ge', '≥'],
    ['lt', '<'],
    ['le', '≤'],
    ['contains', 'contém'],
    ['startswith', 'começa com'],
    ['isnull', 'é nulo'],
    ['notnull', 'não é nulo']
];

function carregarFiltros(layoutId) {
    const salvo = (prefs.filtersByLayout || {})[layoutId];
    const obj = Array.isArray(salvo) ? { filters: salvo } : (salvo || {});
    G.filters = (obj.filters || []).map(f => ({ column: f.column || '', operator: f.operator || 'eq', value: f.value || '', logic: f.logic === 'or' ? 'or' : 'and' }));
    G.crit = {
        distinct: !!obj.distinct,
        orderBy: (obj.orderBy || []).map(o => ({ column: o.column || '', direction: o.direction === 'desc' ? 'desc' : 'asc' })),
        groupBy: (obj.groupBy || []).map(c => String(c || '')),
        limit: obj.limit ? String(obj.limit) : ''
    };
}

function salvarFiltros() {
    const id = G.el.layout.value;
    if (!id) return;
    prefs.filtersByLayout = {
        ...(prefs.filtersByLayout || {}),
        [id]: {
            filters: G.filters.map(f => ({ column: f.column, operator: f.operator, value: f.value, logic: f.logic })),
            distinct: G.crit.distinct,
            orderBy: G.crit.orderBy.map(o => ({ column: o.column, direction: o.direction })),
            groupBy: G.crit.groupBy.slice(),
            limit: G.crit.limit
        }
    };
}

function renderCriterios() {
    const box = G.el.crit;
    if (!box) return;
    box.replaceChildren();
    const cols = layoutColumnNames();
    const colSelect = (valor, aoMudar) => {
        const sel = h('select', { onchange: () => aoMudar(sel.value) },
            h('option', { value: '', text: 'Coluna…' }),
            ...cols.map(c => h('option', { value: c, text: c })));
        sel.value = valor;
        return sel;
    };
    const remover = aoClicar => h('button', { class: 'btn ghost icon', title: 'Remover', onclick: aoClicar }, icon('x', 'sm'));
    const titulo = (texto, aoAdicionar, rotulo) => h('div', { class: 'crit-title' },
        h('span', { text: texto }),
        h('button', { class: 'btn sm ghost', onclick: aoAdicionar }, icon('plus', 'sm'), rotulo));

    box.append(titulo('Ordenar por', () => {
        G.crit.orderBy.push({ column: '', direction: 'asc' });
        salvarFiltros();
        renderCriterios();
    }, 'Adicionar'));
    G.crit.orderBy.forEach((o, i) => {
        const dir = h('select', { onchange: () => { o.direction = dir.value; salvarFiltros(); } },
            h('option', { value: 'asc', text: 'Crescente (A→Z)' }),
            h('option', { value: 'desc', text: 'Decrescente (Z→A)' }));
        dir.value = o.direction;
        box.append(h('div', { class: 'crit-row' },
            colSelect(o.column, v => { o.column = v; salvarFiltros(); }), dir,
            remover(() => { G.crit.orderBy.splice(i, 1); salvarFiltros(); renderCriterios(); })));
    });

    box.append(titulo('Agrupar por', () => {
        G.crit.groupBy.push('');
        salvarFiltros();
        renderCriterios();
    }, 'Adicionar'));
    G.crit.groupBy.forEach((c, i) => {
        box.append(h('div', { class: 'crit-row crit-row-1' },
            colSelect(c, v => { G.crit.groupBy[i] = v; salvarFiltros(); }),
            remover(() => { G.crit.groupBy.splice(i, 1); salvarFiltros(); renderCriterios(); })));
    });
    if (G.crit.groupBy.length) box.append(h('p', { class: 'hint', style: 'margin:0 0 10px', text: 'Gera uma linha por combinação das colunas escolhidas.' }));

    const distinto = h('input', { type: 'checkbox', onchange: () => { G.crit.distinct = distinto.checked; salvarFiltros(); } });
    distinto.checked = G.crit.distinct;
    const limite = h('input', {
        type: 'number', min: '0', placeholder: '0 = todos', value: G.crit.limit,
        oninput: () => { G.crit.limit = limite.value; salvarFiltros(); }
    });
    box.append(
        h('label', { class: 'check', style: 'margin:6px 0 10px' }, distinto,
            h('span', {}, 'Somente valores distintos', h('small', { text: 'Remove linhas repetidas (DISTINCT).' }))),
        h('div', { class: 'field', style: 'margin:0' }, h('label', { text: 'Limitar a quantidade de registros' }), limite));
}

function layoutColumnNames() {
    const d = S.layoutDetail && S.layoutDetail.id === G.el.layout.value ? S.layoutDetail : null;
    return d ? d.columns.map(c => c.name) : [];
}

async function refreshFilterColumns() {
    const id = G.el.layout.value;
    if (id && (!S.layoutDetail || S.layoutDetail.id !== id)) {
        try {
            S.layoutDetail = await call('layouts.get', {
                id
            });
        } catch { }
    }
    renderFilters();
}

function renderFilters() {
    const cols = layoutColumnNames();
    const box = G.el.filters;
    box.replaceChildren();
    if (!G.filters.length) box.append(h('p', {
        class: 'hint',
        style: 'margin:0 0 10px',
        text: 'Sem filtros: todos os registros da tabela entram no JSON.'
    }));
    G.filters.forEach((f, i) => {
        if (i > 0) {
            const lg = h('select', {
                class: 'logic',
                onchange: () => {
                    f.logic = lg.value;
                    salvarFiltros();
                }
            }, h('option', { value: 'and', text: 'E (todas)' }), h('option', { value: 'or', text: 'OU (qualquer)' }));
            lg.value = f.logic || 'and';
            box.append(h('div', { class: 'logic-row' }, lg));
        }
        const col = h('select', {
            onchange: () => {
                f.column = col.value;
                salvarFiltros();
            }
        },
            h('option', {
                value: '',
                text: 'Coluna…'
            }), ...cols.map(c => h('option', {
                value: c,
                text: c
            })));
        col.value = f.column;
        const op = h('select', {
            onchange: () => {
                f.operator = op.value;
                val.disabled = ['isnull', 'notnull'].includes(f.operator);
                salvarFiltros();
            }
        },
            ...OPS.map(([v, t]) => h('option', {
                value: v,
                text: t
            })));
        op.value = f.operator;
        const val = h('input', {
            type: 'text',
            placeholder: 'valor',
            value: f.value,
            oninput: () => {
                f.value = val.value;
                salvarFiltros();
            }
        });
        val.disabled = ['isnull', 'notnull'].includes(f.operator);
        box.append(h('div', {
            class: 'filter-row'
        }, col, op, val,
            h('button', {
                class: 'btn ghost icon',
                title: 'Remover',
                onclick: () => {
                    G.filters.splice(i, 1);
                    salvarFiltros();
                    renderFilters();
                }
            }, icon('x', 'sm'))));
    });
    renderCriterios();
    renderPos();
}

function renderGerarTabs() {
    const e = G.el;
    const tabs = [
        ['consulta', 'Consulta', 'db'],
        ['previa', 'Prévia', 'eye'],
        ['json', 'JSON', 'code']
    ];
    e.tabs.replaceChildren(...tabs.map(([k, t, ic]) =>
        h('button', {
            class: 'tab' + (G.tab === k ? ' on' : ''),
            onclick: () => {
                G.tab = k;
                renderGerarTabs();
            }
        }, icon(ic, 'sm'), t)));
    const p = e.panel;
    p.replaceChildren();

    if (G.tab === 'consulta') {
        if (!G.preview) return p.append(emptyBox('db', 'Veja a consulta antes de executar', 'Escolha conexão e layout e clique em “Pré-visualizar”. Para bancos, o SQL é montado no dialeto do provider, com filtros sempre parametrizados.'));
        const pr = G.preview;
        p.append(
            h('div', {
                class: 'toolbar'
            }, h('span', {
                class: 'muted',
                text: 'SQL gerado'
            }), h('span', {
                class: 'spacer'
            }),
                h('button', {
                    class: 'btn sm',
                    onclick: () => copy(formatarSql(pr.sql))
                }, icon('copy', 'sm'), 'Copiar')),
            codeBlock(highlightSql(formatarSql(pr.sql)), true),
            pr.parameters.length ? h('p', {
                class: 'muted mono',
                style: 'font-size:12px',
                text: 'Parâmetros: ' + pr.parameters.join('  ·  ')
            }) : null,
            ...pr.warnings.map(w => h('div', {
                class: 'banner warn'
            }, icon('alert'), h('div', {
                text: w
            }))));
    }

    if (G.tab === 'previa') {
        if (!G.preview) return p.append(emptyBox('eye', 'Nenhuma prévia ainda', 'A prévia lê todos os registros da consulta e mostra os valores já convertidos pelo layout.'));
        const pr = G.preview;
        p.append(
            h('div', {
                class: 'toolbar'
            },
                h('span', {
                    class: 'chip ok'
                }, h('span', {
                    class: 'dot'
                }), pr.totalRows != null ? `${nf(pr.totalRows)} registro(s) no total` : 'total desconhecido'),
                h('span', {
                    class: 'muted',
                    text: `mostrando ${pr.rows.length}`
                })),
            pr.rows.length ? h('div', {
                class: 'table-wrap'
            }, h('table', {
                class: 't'
            },
                h('thead', {}, h('tr', {}, ...pr.columns.map(c => h('th', {
                    text: c
                })))),
                h('tbody', {}, ...pr.rows.map(r => h('tr', {}, ...r.map(v => v === null ? h('td', {
                    class: 'null',
                    text: 'null'
                }) : h('td', {
                    title: v,
                    text: v
                }))))))) :
                emptyBox('file', 'Nenhum registro', 'Os filtros atuais não retornaram linhas.'));
    }

    if (G.tab === 'json') {
        const json = G.lastResult && G.lastResult.json ? G.lastResult.json : G.preview ? G.preview.json : null;
        const src = G.lastResult && G.lastResult.json ? 'JSON virtual gerado' : 'Prévia do JSON (primeiras linhas)';
        if (!json) return p.append(emptyBox('code', 'Sem JSON para mostrar', 'Use “Pré-visualizar”, ou gere em modo Virtual para ver o resultado completo aqui.'));
        const big = json.length > 300000;
        p.append(
            h('div', {
                class: 'toolbar'
            }, h('span', {
                class: 'muted',
                text: src + (big ? ' — exibindo os primeiros 300 KB' : '')
            }), h('span', {
                class: 'spacer'
            }),
                h('button', {
                    class: 'btn sm',
                    onclick: () => copy(json)
                }, icon('copy', 'sm'), 'Copiar'),
                h('button', {
                    class: 'btn sm',
                    onclick: () => saveJson(json)
                }, icon('save', 'sm'), 'Salvar como…')),
            codeBlock(highlightJson(big ? json.slice(0, 300000) : json)));
    }

}

function emptyBox(ic, title, text) {
    return h('div', {
        class: 'empty card'
    }, icon(ic, 'lg'), h('h2', {
        text: title
    }), h('p', {
        text
    }));
}

function codeBlock(html, wrap) {
    const pre = h('pre', {
        class: 'code' + (wrap ? ' wrap' : '')
    });
    pre.innerHTML = html;
    return pre;
}

async function copy(text) {
    try {
        await navigator.clipboard.writeText(text);
        toast('Copiado.', 'ok');
    } catch {
        toast('Não foi possível copiar.', 'err');
    }
}

async function saveJson(content) {
    try {
        const p = await call('file.save', {
            name: 'saida.json',
            content
        });
        if (p) toast('Arquivo salvo: ' + p, 'ok');
    } catch (err) {
        toast(err.message, 'err');
    }
}

function logLine(l) {
    return h('div', {
        class: l.level
    }, h('time', {
        text: new Date(l.time).toLocaleTimeString('pt-BR')
    }), h('span', {
        text: l.message
    }));
}

function resultSummary(r) {
    const wrap = h('div');
    wrap.append(h('div', {
        class: 'summary'
    },
        h('div', {
            class: 'stat ' + (r.success ? 'ok' : 'bad')
        }, h('small', {
            text: 'Resultado'
        }), h('b', {
            text: r.success ? 'Concluído' : r.cancelled ? 'Cancelado' : 'Falhou'
        })),
        h('div', {
            class: 'stat'
        }, h('small', {
            text: 'Registros'
        }), h('b', {
            text: nf(r.rows)
        })),
        h('div', {
            class: 'stat'
        }, h('small', {
            text: 'Tempo'
        }), h('b', {
            text: fmtMs(r.elapsedMs)
        })),
        r.issueCount ? h('div', {
            class: 'stat bad'
        }, h('small', {
            text: 'Conversões com falha'
        }), h('b', {
            text: nf(r.issueCount)
        })) : null));
    if (r.error) wrap.append(h('div', {
        class: 'banner err'
    }, icon('alert'), h('div', {
        text: r.error
    })));
    if (r.files && r.files.length) wrap.append(h('div', {
        class: 'files'
    }, ...r.files.map(f =>
        h('div', {
            class: 'file'
        }, icon('file'), h('span', {
            class: 'path',
            title: f.path
        }, h('bdi', {
            text: f.path
        })),
            h('small', {
                text: `${nf(f.rows)} reg. · ${fmtBytes(f.bytes)}`
            }),
            h('button', {
                class: 'btn sm',
                onclick: () => call('shell.open', {
                    path: f.path
                }).catch(e => toast(e.message, 'err'))
            }, icon('folder', 'sm'), 'Mostrar')))));
    const empties = Object.entries(r.emptyByColumn || {}).sort((a, b) => b[1] - a[1]);
    if (r.success && empties.length) wrap.append(h('div', {
        class: 'banner warn'
    }, icon('info'),
        h('div', {}, h('b', {
            text: 'Colunas com valores vazios'
        }),
            empties.slice(0, 8).map(([c, n]) => `${c}: ${nf(n)}`).join('  ·  ') + (empties.length > 8 ? `  ·  +${empties.length - 8}` : ''))));
    if (r.issues && r.issues.length) wrap.append(h('div', {
        class: 'banner err'
    }, icon('alert'),
        h('div', {}, h('b', {
            text: `Exemplos de valores que viraram null (${nf(r.issueCount)} no total)`
        }), r.issues.slice(0, 5).join(' | '))));
    return wrap;
}

function setBusy(busy, text) {
    const e = G.el;
    e.spin.style.display = busy ? '' : 'none';
    e.status.textContent = text || (busy ? 'Processando…' : 'Pronto.');
    e.btnPreview.disabled = busy;
    e.btnRun.disabled = busy;
}


function buildRequest() {
    const e = G.el;

    if (!e.profile.value) {
        toast('Selecione uma conexão.', 'err');
        return null;
    }

    if (!e.layout.value) {
        toast('Selecione um layout.', 'err');
        return null;
    }

    return {
        profileId: e.profile.value,
        layoutId: e.layout.value,
        table: e.table.value.trim() || null,

        filters: G.filters.filter(f => f.column).map(f => ({
            column: f.column,
            operator: f.operator,
            value: f.value,
            logic: f.logic === 'or' ? 'or' : 'and'
        })),

        distinct: G.crit.distinct,

        orderBy: G.crit.orderBy
            .filter(o => o.column)
            .map(o => ({
                column: o.column,
                direction: o.direction
            })),

        groupBy: G.crit.groupBy.filter(Boolean),
        limit: parseInt(G.crit.limit || '0', 10) || 0,
        mode: G.mode,
        outputFolder: e.folder.value.trim() || null,
        fileName: e.fileName.value.trim() || '{layout}_{date}_{time}',
        maxPerFile: parseInt(e.maxPer.value || '0', 10) || 0,
        emptyArrayAsNull: e.emptyNull.checked,
        after: posEfetivo(),
    };
}


async function doPreview() {
    const req = buildRequest();
    if (!req) return;
    setBusy(true, 'Conectando e lendo a prévia…');
    try {
        G.preview = await call('generate.preview', {
            request: { ...req, previewLimit: 0 }
        });
        G.lastResult = null;
        G.tab = 'previa';
        renderGerarTabs();
        toast('Prévia carregada.', 'ok');
    } catch (err) {
        toast(err.message, 'err');
        G.tab = 'consulta';
        renderGerarTabs();
    }
    setBusy(false);
}

async function doRun() {
    const req = buildRequest();
    if (!req) return;
    if (req.mode === 'files' && !req.outputFolder) return toast('Escolha a pasta de destino.', 'err');
    G.logs = [];
    G.pct = 0;
    G.lastResult = null;
    G.running = true;
    renderGerarTabs();
    setBusy(true, 'Gerando…');
    G.el.btnRun.style.display = 'none';
    G.el.btnPreview.style.display = 'none';
    G.el.btnCancel.style.display = '';
    try {
        const r = await call('generate.start', {
            request: req
        });
        G.runId = r.runId;
    } catch (err) {
        finishRun(null, err.message);
    }
}

async function doCancel() {
    if (G.runId) {
        G.el.status.textContent = 'Cancelando…';
        await call('generate.cancel', {
            runId: G.runId
        });
    }
}

function finishRun(result, errorMsg) {
    G.running = false;
    G.runId = null;
    G.lastResult = result || {
        success: false,
        error: errorMsg,
        rows: 0,
        elapsedMs: 0,
        files: []
    };
    G.el.btnRun.style.display = '';
    G.el.btnPreview.style.display = '';
    G.el.btnCancel.style.display = 'none';
    setBusy(false, G.lastResult.success ? `Concluído: ${nf(G.lastResult.rows)} registro(s).` : 'Execução finalizada com problemas.');
    if (G.lastResult.success) {
        toast(G.lastResult.files && G.lastResult.files.length ? `JSON gerado (${G.lastResult.files.length} arquivo[s]).` : 'JSON virtual gerado.', 'ok');
        if (G.mode === 'virtual' && G.lastResult.json) G.tab = 'json';
    } else toast(G.lastResult.error || 'A execução falhou.', 'err');
    G.pct = G.lastResult.success ? 100 : G.pct;
    renderGerarTabs();
    loadHistory();
}

on('log', d => {
    if (d.runId !== G.runId) return;
    G.logs.push(d.entry);
    if (d.entry.percent != null) G.pct = d.entry.percent;
    G.el.status.textContent = d.entry.message.length > 90 ? d.entry.message.slice(0, 90) + '…' : d.entry.message;
});
on('done', d => {
    if (d.runId === G.runId) finishRun(d.result);
});

function renderConexoes() {
    const root = $('#view-conexoes');
    if (!S.profiles.length) {
        root.replaceChildren(h('div', {
            class: 'empty card'
        }, icon('plug', 'lg'), h('h2', {
            text: 'Nenhuma conexão ainda'
        }),
            h('p', {
                text: 'Cadastre uma fonte de dados (banco, CSV, TXT ou Excel) para o gerador ler os registros.'
            }),
            h('button', {
                class: 'btn primary',
                onclick: () => openConnDialog()
            }, icon('plus'), 'Nova conexão')));
        return;
    }
    root.replaceChildren(h('div', {
        class: 'cards'
    }, ...S.profiles.map(p => {
        const st = S.status[p.id];
        const prov = providerByKey(p.providerKey) || {
            key: p.providerKey
        };
        return h('div', {
            class: 'conn'
        },
            h('div', {
                class: 'head'
            },
                h('div', {
                    class: 'pv',
                    text: abbrOf(prov)
                }),
                h('div', {
                    style: 'min-width:0;flex:1'
                }, h('h4', {
                    text: p.name,
                    title: p.name
                }), h('div', {
                    class: 'sub',
                    text: `${provName(p.providerKey)} · ${p.summary || '—'}`,
                    title: p.summary
                })),
                h('button', {
                    class: 'star-btn' + (p.isDefault ? ' on' : ''),
                    title: p.isDefault ? 'Conexão padrão (clique para remover)' : 'Usar como conexão padrão em Gerar JSON',
                    'aria-pressed': p.isDefault ? 'true' : 'false',
                    onclick: () => setDefaultProfile(p)
                }, icon('star'))),
            st ? h('span', {
                class: 'chip ' + st.state,
                title: st.state === 'err' ? st.text + '\n(clique para expandir/recolher)' : null,
                onclick: st.state === 'err' ? (e) => e.currentTarget.classList.toggle('open') : null
            }, h('span', {
                class: 'dot'
            }), h('span', {
                class: 'ctext',
                text: st.text
            })) : h('span', {
                class: 'chip'
            }, h('span', {
                class: 'dot'
            }), 'Não testada'),
            h('div', {
                class: 'foot'
            },
                h('button', {
                    class: 'btn sm',
                    disabled: prov.enabled === false,
                    title: prov.enabled === false ? 'Provider desativado' : null,
                    onclick: () => testSaved(p)
                }, icon('refresh', 'sm'), 'Testar'),
                h('button', {
                    class: 'btn sm',
                    onclick: () => openConnDialog(p)
                }, icon('edit', 'sm'), 'Editar'),
                h('span', {
                    class: 'spacer'
                }),
                h('button', {
                    class: 'btn sm ghost danger',
                    title: 'Excluir',
                    onclick: () => delProfile(p)
                }, icon('trash', 'sm'))));
    })));
}

async function testSaved(p) {
    S.status[p.id] = {
        state: 'busy',
        text: 'Testando…'
    };
    renderConexoes();
    try {
        const r = await call('profiles.test', {
            profile: {
                id: p.id,
                name: p.name,
                providerKey: p.providerKey,
                mode: p.mode,
                fields: p.fields,
                rawConnectionString: null
            }
        });
        S.status[p.id] = r.ok ? {
            state: 'ok',
            text: `Conectado em ${fmtMs(r.elapsedMs)}${r.serverVersion ? ' · v' + r.serverVersion : ''}`
        } : {
            state: 'err',
            text: r.message
        };
    } catch (err) {
        S.status[p.id] = {
            state: 'err',
            text: err.message
        };
    }
    renderConexoes();
}

async function setDefaultProfile(p) {
    const tornar = !p.isDefault;
    await call('profiles.setDefault', {
        id: tornar ? p.id : ''
    });
    await loadProfiles();
    if (tornar && G.el.profile) {
        G.el.profile.value = p.id;
        G.el.profile.onchange();
    }
    toast(tornar ? `“${p.name}” é a conexão padrão.` : 'Conexão padrão removida.', 'ok');
}

async function delProfile(p) {
    if (!(await askConfirm('Excluir conexão', `Excluir “${p.name}”? Esta ação não pode ser desfeita.`, 'Excluir'))) return;
    await call('profiles.delete', {
        id: p.id
    });
    await loadProfiles();
    toast('Conexão excluída.', 'ok');
}

let D = null;

async function openConnDialog(existing) {
    D = existing ?
        {
            id: existing.id,
            name: existing.name,
            providerKey: existing.providerKey,
            mode: existing.mode,
            fields: {
                ...existing.fields
            },
            raw: '',
            hasSecret: existing.hasSecret,
            hasRaw: existing.hasRaw,
            test: null
        } :
        {
            id: crypto.randomUUID().replace(/-/g, ''),
            name: '',
            providerKey: S.providers[0].key,
            mode: 'fields',
            fields: {},
            raw: '',
            hasSecret: false,
            hasRaw: false,
            test: null
        };
    if (!existing) applyDefaults();
    if (existing && existing.mode === 'raw' && existing.hasRaw) {
        try {
            D.raw = (await call('profiles.getRaw', { id: existing.id })) || '';
        } catch (e) {
            D.raw = '';
        }
    }
    renderConnDialog();
    $('#dlgConn').showModal();
}

function applyDefaults() {
    const p = providerByKey(D.providerKey);
    D.fields = {};
    p.fields.forEach(f => {
        if (f.default != null) D.fields[f.id] = f.default;
    });
}

function switchProvider(key) {
    D.providerKey = key;
    D.mode = 'fields';
    D.raw = '';
    D.test = null;
    D.hasSecret = false;
    D.hasRaw = false;
    applyDefaults();
    renderConnDialog();
}

function renderConnDialog() {
    const dlg = $('#dlgConn');
    const prov = providerByKey(D.providerKey);
    const off = prov.enabled === false;
    const cat = catOf(prov);
    const cats = [...new Set(S.providers.map(catOf))];
    const modoDev = !!(S.info && S.info.devMode);
    const canRaw = prov.supportsRaw !== false;
    const nameInp = h('input', {
        type: 'text',
        value: D.name,
        placeholder: 'Ex.: Cliente — produção',
        'data-role': 'connName',
        oninput: () => {
            D.name = nameInp.value;
            nameInp.classList.remove('invalid');
            setFormError(null);
        }
    });

    const catSeg = cats.length > 1 ?
        h('div', {
            class: 'seg block',
            style: 'margin-bottom:10px'
        }, ...cats.map(c => {
            const dev = !modoDev && c !== 'Banco de dados' && c !== cat;
            return h('button', {
                type: 'button',
                class: (c === cat ? 'on' : '') + (dev ? ' dev' : ''),
                disabled: dev,
                title: dev ? 'Em desenvolvimento — ainda não disponível' : null,
                onclick: () => {
                    if (dev) return;
                    if (c !== cat) switchProvider(S.providers.find(p => catOf(p) === c).key);
                }
            }, h('span', { text: c }), dev ? h('em', { class: 'dev-tag', text: 'Em breve' }) : null);
        })) :
        null;
    const devNote = !modoDev && cats.some(c => c !== 'Banco de dados' && c !== cat) ?
        h('div', {
            class: 'dev-note',
            text: 'Excel, CSV e TXT estão em desenvolvimento e ainda não estão disponíveis. Por enquanto, use Banco de dados.'
        }) : null;

    const provBtns = h('div', {
        class: 'providers'
    }, ...S.providers.filter(p => catOf(p) === cat).map(p =>
        h('button', {
            class: 'pbtn' + (p.key === D.providerKey ? ' on' : '') + (p.enabled === false ? ' off' : ''),
            type: 'button',
            disabled: p.enabled === false,
            title: p.enabled === false ? 'Desativado' : null,
            onclick: () => {
                if (p.key !== D.providerKey) switchProvider(p.key);
            }
        }, h('b', {
            text: abbrOf(p)
        }), h('span', {
            text: p.name
        }))));

    let rawSwitch = null;
    if (canRaw) rawSwitch = h('input', {
        type: 'checkbox',
        checked: D.mode === 'raw',
        disabled: off,
        onchange: async () => {
            const toRaw = rawSwitch.checked;
            rawSwitch.disabled = true;
            try {
                if (toRaw) await convertFieldsToRaw();
                else await convertRawToFields();
                D.mode = toRaw ? 'raw' : 'fields';
                D.test = null;
                renderConnDialog();
            } catch (err) {
                rawSwitch.checked = !toRaw;
                rawSwitch.disabled = false;
                toast(err.message, 'err');
            }
        }
    });

    let body;
    if (canRaw && D.mode === 'raw') {
        const ta = h('textarea', {
            placeholder: D.hasRaw ? '•••••• (string salva — digite para substituir ou desmarque a opção para ver os campos)' : 'Server=...;Database=...;User Id=...;Password=...',
            oninput: () => {
                D.raw = ta.value;
            }
        });
        ta.value = D.raw;
        body = h('div', {
            class: 'field'
        }, h('label', {
            text: 'String de conexão'
        }), ta, h('span', {
            class: 'hint',
            text: 'Fica criptografada neste computador ao salvar.'
        }));
    } else {
        body = renderFields(prov);
    }

    D.testBox = h('div');
    paintTest();
    D.errBox = h('div', {
        class: 'dlg-error'
    });
    paintFormError();

    dlg.replaceChildren(
        h('div', {
            class: 'dlg-head'
        }, h('h2', {
            text: S.profiles.some(p => p.id === D.id) ? 'Editar conexão' : 'Nova conexão'
        }),
            h('button', {
                class: 'btn ghost icon',
                type: 'button',
                onclick: () => dlg.close()
            }, icon('x'))),
        h('div', {
            class: 'dlg-body'
        },
            h('div', {
                class: 'field'
            }, h('label', {
                text: 'Nome'
            }), nameInp),
            h('div', {
                class: 'lbl',
                style: 'margin-bottom:8px',
                text: 'Tipo de origem'
            }), catSeg, devNote,
            h('div', {
                class: 'lbl',
                style: 'margin-bottom:8px',
                text: 'Provider'
            }), provBtns,
            body,
            rawSwitch ? h('label', {
                class: 'check',
                style: 'margin-top:6px' + (off ? ';opacity:.45;cursor:not-allowed' : '')
            }, rawSwitch,
                h('span', {}, 'Usar string de conexão completa', h('small', {
                    text: 'Para cenários avançados. Marcar/desmarcar converte os campos e a string automaticamente.'
                }))) : null,
            off ? h('div', {
                class: 'hint warnline',
                style: 'margin-top:8px',
                text: 'Este provider está desativado: não é possível usar string completa, testar nem salvar.'
            }) : null,
            D.testBox),
        D.errBox,
        h('div', {
            class: 'dlg-foot'
        },
            h('button', {
                class: 'btn',
                type: 'button',
                disabled: off,
                onclick: testDraft
            }, icon('refresh'), prov.testLabel || 'Testar conexão'),
            h('span', {
                class: 'spacer'
            }),
            h('button', {
                class: 'btn',
                type: 'button',
                onclick: () => dlg.close()
            }, 'Cancelar'),
            h('button', {
                class: 'btn primary',
                type: 'button',
                disabled: off,
                onclick: saveDraft
            }, icon('check'), 'Salvar')));
}

async function convertFieldsToRaw() {
    const raw = await call('profiles.toRaw', {
        profile: {
            ...draftProfile(),
            mode: 'fields',
            rawConnectionString: null
        }
    });
    if (raw) {
        D.raw = raw;
        D.hasRaw = false;
    }
}

async function convertRawToFields() {
    const raw = (D.raw || '').trim();
    if (!raw && !D.hasRaw) return;
    const parsed = await call('profiles.fromRaw', {
        providerKey: D.providerKey,
        profileId: D.id,
        raw
    });
    const keep = D.fields.commandTimeout ? {
        commandTimeout: D.fields.commandTimeout
    } : {};
    applyDefaults();
    Object.assign(D.fields, keep, parsed);
    D.raw = '';
    D.hasRaw = false;
}

function renderFields(prov) {
    const groups = new Map();
    prov.fields.forEach(f => {
        const g = f.group || '';
        if (!groups.has(g)) groups.set(g, []);
        groups.get(g).push(f);
    });
    const out = [];
    for (const [g, fs] of groups) {
        const items = fs.map(connField);
        if (!g) out.push(...items);
        else out.push(h('details', {
            class: 'grp',
            open: g !== 'Avançado'
        }, h('summary', {
            text: g
        }), h('div', {}, items)));
    }
    return h('div', {}, out);
}

function fieldWrap(f, ...controls) {
    return h('div', {
        class: 'field'
    },
        h('label', {}, f.label, f.required ? h('span', {
            class: 'hint',
            text: 'obrigatório'
        }) : null),
        ...controls, f.hint ? h('span', {
            class: 'hint',
            text: f.hint
        }) : null);
}

function connField(f) {
    if (f.kind === 'bool') {
        const cb = h('input', {
            type: 'checkbox',
            checked: (D.fields[f.id] ?? f.default) === 'true',
            onchange: () => {
                D.fields[f.id] = String(cb.checked);
            }
        });
        return h('div', {
            class: 'field'
        }, h('label', {
            class: 'check'
        }, cb, h('span', {
            text: f.label
        })));
    }
    if (f.kind === 'tribool') {
        const sel = h('select', {
            onchange: () => {
                if (sel.value) D.fields[f.id] = sel.value;
                else delete D.fields[f.id];
            }
        },
            h('option', {
                value: '',
                text: 'Padrão do driver'
            }), h('option', {
                value: 'true',
                text: 'Sim'
            }), h('option', {
                value: 'false',
                text: 'Não'
            }));
        sel.value = D.fields[f.id] ?? '';
        return fieldWrap(f, sel);
    }
    if (f.kind === 'enum') {
        const opts = f.options || [];
        const sel = h('select', {
            onchange: () => {
                D.fields[f.id] = sel.value;
            }
        },
            ...opts.map(o => h('option', {
                value: o.value,
                text: o.label
            })));
        sel.value = D.fields[f.id] ?? f.default ?? (opts[0] ? opts[0].value : '');
        if (D.fields[f.id] === undefined && sel.value) D.fields[f.id] = sel.value;
        return fieldWrap(f, sel);
    }
    if (f.kind === 'file' || f.kind === 'folder') {
        const inp = h('input', {
            type: 'text',
            placeholder: f.placeholder || '',
            autocomplete: 'off',
            oninput: () => {
                D.fields[f.id] = inp.value;
            }
        });
        inp.value = D.fields[f.id] ?? '';
        const pick = h('button', {
            class: 'btn',
            type: 'button',
            onclick: async () => {
                try {
                    const p = await call(f.kind === 'folder' ? 'dialog.folder' : 'dialog.file', {
                        path: inp.value,
                        filter: f.filter
                    });
                    if (p) {
                        inp.value = p;
                        D.fields[f.id] = p;
                    }
                } catch (err) {
                    toast(err.message, 'err');
                }
            }
        }, icon('folder'), 'Escolher');
        return fieldWrap(f, h('div', {
            class: 'row'
        }, h('div', {
            class: 'grow'
        }, inp), pick));
    }
    if (f.kind === 'combo') return comboField(f);

    const type = f.kind === 'password' ? 'password' : f.kind === 'number' ? 'number' : 'text';
    const inp = h('input', {
        type,
        placeholder: f.secret && D.hasSecret ? '•••••• (mantida — digite para trocar)' : (f.placeholder || ''),
        autocomplete: 'off',
        oninput: () => {
            D.fields[f.id] = inp.value;
        }
    });
    inp.value = D.fields[f.id] ?? '';
    return fieldWrap(f, inp);
}

function comboField(f) {
    const opts = f.options || [];
    const status = h('span', {
        class: 'hint'
    });
    const chips = h('div', {
        class: 'opt-chips'
    });
    const inp = h('input', {
        type: 'text',
        placeholder: f.placeholder || '',
        autocomplete: 'off',
        spellcheck: 'false'
    });
    const paint = () => {
        const v = (D.fields[f.id] || '').trim();
        const o = opts.find(x => x.value.toLowerCase() === v.toLowerCase());
        status.textContent = !v ? 'Automático: usa o melhor provider instalado.' :
            o ? (o.installed ? 'Provider instalado neste aplicativo.' : 'Provider não encontrado neste aplicativo.') :
                'Provider personalizado (não verificado).';
        status.classList.toggle('warnline', !!v && !!o && !o.installed);
        chips.replaceChildren(...opts.map(x => h('button', {
            type: 'button',
            class: 'opt-chip ' + (x.installed ? 'ok' : 'miss') + (x.value.toLowerCase() === v.toLowerCase() ? ' on' : ''),
            title: x.label,
            onclick: () => {
                D.fields[f.id] = x.value;
                inp.value = x.value;
                paint();
            }
        }, x.value)));
    };
    inp.value = D.fields[f.id] ?? '';
    inp.addEventListener('input', () => {
        D.fields[f.id] = inp.value;
        paint();
    });
    paint();
    return h('div', {
        class: 'field'
    }, h('label', {
        text: f.label
    }), inp, chips, status, f.hint ? h('span', {
        class: 'hint',
        text: f.hint
    }) : null);
}

function draftProfile() {
    return {
        id: D.id,
        name: D.name.trim(),
        providerKey: D.providerKey,
        mode: D.mode,
        fields: D.fields,
        rawConnectionString: D.raw || null
    };
}

function paintTest() {
    const t = D.test;
    if (!t) return D.testBox.replaceChildren();
    if (t.busy) return D.testBox.replaceChildren(h('div', {
        class: 'testbox'
    }, h('span', {
        class: 'spinner'
    }), 'Testando conexão…'));
    D.testBox.replaceChildren(h('div', {
        class: 'testbox ' + (t.ok ? 'ok' : 'bad')
    }, icon(t.ok ? 'check' : 'alert'),
        h('div', {}, h('b', {
            text: t.ok ? 'Conexão estabelecida' : 'Falha na conexão'
        }),
            h('div', {
                text: t.ok ? `${fmtMs(t.elapsedMs)}${t.serverVersion ? ' · servidor ' + t.serverVersion : ''}` : t.message
            }))));
}

async function testDraft() {
    if (providerByKey(D.providerKey)?.enabled === false) return;
    setFormError(null);
    D.test = {
        busy: true
    };
    paintTest();
    try {
        D.test = await call('profiles.test', {
            profile: draftProfile()
        });
    } catch (err) {
        D.test = {
            ok: false,
            message: err.message
        };
    }
    paintTest();
}

function setFormError(msg) {
    D.formError = msg || null;
    paintFormError();
}

function paintFormError() {
    if (!D || !D.errBox) return;
    if (!D.formError) return D.errBox.replaceChildren();
    D.errBox.replaceChildren(h('div', {
        class: 'testbox bad',
        role: 'alert'
    }, icon('alert'), h('div', {}, h('b', {
        text: 'Não foi possível salvar'
    }), h('div', {
        text: D.formError
    }))));
}

function focusConnName() {
    const inp = $('#dlgConn input[data-role="connName"]');
    if (!inp) return;
    inp.classList.add('invalid');
    inp.scrollIntoView({ block: 'center', behavior: 'smooth' });
    inp.focus({ preventScroll: true });
}

async function saveDraft() {
    if (providerByKey(D.providerKey)?.enabled === false) return;
    if (!D.name.trim()) {
        setFormError('Informe um nome para a conexão.');
        focusConnName();
        return;
    }
    setFormError(null);
    try {
        await call('profiles.save', {
            profile: draftProfile()
        });
        $('#dlgConn').close();
        await loadProfiles();
        toast('Conexão salva.', 'ok');
    } catch (err) {
        setFormError(err.message);
    }
}

async function renderLayouts() {
    const root = $('#view-layouts');
    if (!S.layouts.length) {
        const semLicenca = !S.license || (!S.license.valid && !S.license.bypass);
        root.replaceChildren(h('div', {
            class: 'empty card'
        }, icon(semLicenca ? 'shield' : 'layout', 'lg'), h('h2', {
            text: semLicenca ? 'Nenhum modelo liberado' : 'Nenhum layout encontrado'
        }),
            h('p', {
                text: semLicenca
                    ? 'Importe a licença do cliente (.lic) enviada pelo fornecedor para liberar os modelos contratados.'
                    : 'Coloque um XML na pasta Layouts ou use “Importar XML”.'
            })));
        return;
    }
    if (!S.layoutId || !layoutById(S.layoutId)) S.layoutId = S.layouts[0].id;
    if (!S.layoutDetail || S.layoutDetail.id !== S.layoutId) {
        try {
            S.layoutDetail = await call('layouts.get', {
                id: S.layoutId
            });
        } catch (err) {
            toast(err.message, 'err');
        }
    }
    const d = S.layoutDetail;
    const list = h('div', {
        class: 'lay-list'
    }, ...S.layouts.map(l =>
        h('button', {
            class: 'lay-item' + (l.id === S.layoutId ? ' on' : ''),
            onclick: () => {
                S.layoutId = l.id;
                S.layoutDetail = null;
                renderLayouts();
            }
        },
            h('b', {
                text: l.name
            }), h('small', {
                text: `${l.id} · ${l.source}`
            }),
            h('div', {
                class: 'badges'
            },
                h('span', {
                    class: 'badge',
                    text: `${l.columns} colunas`
                }),
                l.errors ? h('span', {
                    class: 'badge err',
                    text: `${l.errors} erro(s)`
                }) : h('span', {
                    class: 'badge ok',
                    text: 'válido'
                }),
                l.warnings ? h('span', {
                    class: 'badge warn',
                    text: `${l.warnings} aviso(s)`
                }) : null))));

    const tabs = [
        ['colunas', 'Colunas'],
        ['json', 'Estrutura JSON'],
        ['validacao', 'Validação'],
        ['xml', 'XML']
    ];
    const tabBar = h('div', {
        class: 'tabs'
    }, ...tabs.map(([k, t]) =>
        h('button', {
            class: 'tab' + (S.layoutTab === k ? ' on' : ''),
            onclick: () => {
                S.layoutTab = k;
                renderLayouts();
            }
        }, t,
            k === 'validacao' && d && d.findings.length ? h('span', {
                class: 'badge ' + (d.findings.some(f => f.level === 'error') ? 'err' : d.findings.some(f => f.level === 'warning') ? 'warn' : ''),
                text: String(d.findings.length)
            }) : null)));

    const panel = h('div');
    if (d) {
        if (S.layoutTab === 'colunas') panel.append(h('div', {
            class: 'table-wrap'
        }, h('table', {
            class: 't'
        },
            h('thead', {}, h('tr', {}, ...['#', 'Coluna', 'Tipo', 'Formato', 'Descrição', 'Ordena'].map(x => h('th', {
                text: x
            })))),
            h('tbody', {}, ...d.columns.map((c, i) => h('tr', {},
                h('td', {
                    class: 'mono muted',
                    text: String(i + 1)
                }), h('td', {
                    class: 'mono',
                    text: c.name
                }), h('td', {
                    text: c.type
                }),
                h('td', {
                    class: 'mono',
                    text: c.format || '—'
                }), h('td', {
                    text: c.description || '—'
                }), h('td', {
                    text: c.orderBy ? 'sim' : ''
                })))))));
        if (S.layoutTab === 'json') panel.append(h('div', {
            class: 'card'
        }, d.tree ? renderTree(d) : h('p', {
            class: 'muted',
            text: 'Sem estrutura JSON.'
        })),
            h('p', {
                class: 'hint'
            }, 'Verde = lido da fonte (Columnrefe) · amarelo = valor fixo · vermelho = valor fixo parecido com nome de coluna (provável erro).'));
        if (S.layoutTab === 'validacao') panel.append(...(d.findings.length ? d.findings.map(f =>
            h('div', {
                class: 'find ' + f.level
            }, icon(f.level === 'info' ? 'info' : 'alert'), h('div', {}, h('code', {
                text: f.code
            }), f.message))) : [h('div', {
                class: 'banner'
            }, icon('check'), h('div', {
                text: 'Nenhum problema encontrado.'
            }))]));
        if (S.layoutTab === 'xml') panel.append(h('div', {
            class: 'toolbar'
        }, h('span', {
            class: 'muted mono',
            text: d.file
        }), h('span', {
            class: 'spacer'
        }),
            h('button', {
                class: 'btn sm',
                onclick: () => copy(d.xml)
            }, icon('copy', 'sm'), 'Copiar')),
            (() => {
                const pre = h('pre', {
                    class: 'code'
                });
                pre.textContent = d.xml.replace(/^\uFEFF/, '');
                return pre;
            })());
    }
    root.replaceChildren(h('div', {
        class: 'lay'
    }, list, h('div', {}, d ? h('div', {
        class: 'row',
        style: 'margin-bottom:12px'
    },
        h('div', {}, h('h2', {
            style: 'margin:0;font-size:17px',
            text: d.name
        }), h('span', {
            class: 'muted mono',
            text: `tabela ${d.table} (${d.alias}) → ${d.rootName || '?'}[]`
        }))) : null, tabBar, panel)));
}

function renderTree(d) {
    const sus = new Set(d.findings.filter(f => f.code === 'VALOR_PARECE_COLUNA').map(f => f.path));
    const walk = (n, path) => {
        const here = path ? path + ' → ' + n.name : n.name;
        let tail;
        if (n.columnRef) tail = h('span', {
            class: 'bind',
            text: `⟵ ${n.columnRef}${n.format ? '  [' + n.format + ']' : ''}`
        });
        else if (n.value !== null && n.value !== undefined && !n.children.length) tail = h('span', {
            class: sus.has(here) ? 'sus' : 'fix',
            text: `= "${n.value}"${sus.has(here) ? '  ⚠ é nome de coluna?' : ''}`
        });
        else if (!n.children.length && n.type !== 'array') tail = h('span', {
            class: 'nul',
            text: 'sem origem → null'
        });
        else if (!n.children.length) tail = h('span', {
            class: 'nul',
            text: '[ ] vazio'
        });
        const li = h('li', {}, h('span', {
            class: 'nm',
            text: n.name
        }), h('span', {
            class: 'ty',
            text: n.type
        }), tail);
        if (n.children.length) li.append(h('ul', {}, ...n.children.map(c => walk(c, here))));
        return li;
    };
    return h('div', {
        class: 'tree'
    }, h('ul', {}, walk(d.tree, '')));
}

function applyLicenseLock() {
    const L = S.license;
    const bloqueado = !L || !L.valid;
    const app = document.querySelector('.app');
    if (app) app.inert = bloqueado;
    let el = document.getElementById('lockScreen');
    if (!bloqueado) {
        if (el) el.remove();
        return;
    }
    if (!el) {
        el = h('div', { id: 'lockScreen', class: 'lock', role: 'alertdialog', 'aria-modal': 'true' });
        document.body.appendChild(el);
    }
    lockMostrar(el, 'inicio');
}

const QR = (() => {
    const ECC_POR_BLOCO = [0, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30];
    const NUM_BLOCOS = [0, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25];
    const rawModulos = v => {
        let r = (16 * v + 128) * v + 64;
        if (v >= 2) {
            const n = Math.floor(v / 7) + 2;
            r -= (25 * n - 10) * n - 55;
            if (v >= 7) r -= 36;
        }
        return r;
    };
    const dadosCw = v => Math.floor(rawModulos(v) / 8) - ECC_POR_BLOCO[v] * NUM_BLOCOS[v];

    const gfMul = (x, y) => {
        let z = 0;
        for (let i = 7; i >= 0; i--) {
            z = (z << 1) ^ ((z >>> 7) * 0x11D);
            z ^= ((y >>> i) & 1) * x;
        }
        return z;
    };
    const rsDivisor = grau => {
        const r = new Array(grau).fill(0);
        r[grau - 1] = 1;
        let raiz = 1;
        for (let i = 0; i < grau; i++) {
            for (let j = 0; j < r.length; j++) {
                r[j] = gfMul(r[j], raiz);
                if (j + 1 < r.length) r[j] ^= r[j + 1];
            }
            raiz = gfMul(raiz, 2);
        }
        return r;
    };
    const rsResto = (dados, div) => {
        const r = div.map(() => 0);
        for (const b of dados) {
            const f = b ^ r.shift();
            r.push(0);
            div.forEach((c, i) => { r[i] ^= gfMul(c, f); });
        }
        return r;
    };
    const bit = (x, i) => ((x >>> i) & 1) !== 0;

    function codificar(texto) {
        const bytes = Array.from(new TextEncoder().encode(texto));
        let ver = 1;
        for (; ; ver++) {
            if (ver > 40) throw new Error('Texto grande demais para o QR code.');
            if (4 + (ver <= 9 ? 8 : 16) + bytes.length * 8 <= dadosCw(ver) * 8) break;
        }
        const bits = [];
        const put = (val, n) => { for (let i = n - 1; i >= 0; i--) bits.push((val >>> i) & 1); };
        put(4, 4);
        put(bytes.length, ver <= 9 ? 8 : 16);
        bytes.forEach(b => put(b, 8));
        const cap = dadosCw(ver) * 8;
        put(0, Math.min(4, cap - bits.length));
        put(0, (8 - bits.length % 8) % 8);
        for (let pad = 0xEC; bits.length < cap; pad ^= 0xEC ^ 0x11) put(pad, 8);
        const dados = [];
        for (let i = 0; i < bits.length; i += 8) {
            let v = 0;
            for (let j = 0; j < 8; j++) v = (v << 1) | bits[i + j];
            dados.push(v);
        }

        const nb = NUM_BLOCOS[ver], eccLen = ECC_POR_BLOCO[ver];
        const raw = Math.floor(rawModulos(ver) / 8);
        const curtos = nb - raw % nb, lenCurto = Math.floor(raw / nb);
        const div = rsDivisor(eccLen);
        const blocos = [];
        for (let i = 0, k = 0; i < nb; i++) {
            const d = dados.slice(k, k + lenCurto - eccLen + (i < curtos ? 0 : 1));
            k += d.length;
            const ecc = rsResto(d, div);
            if (i < curtos) d.push(0);
            blocos.push(d.concat(ecc));
        }
        const tudo = [];
        for (let i = 0; i < blocos[0].length; i++)
            blocos.forEach((b, j) => { if (i !== lenCurto - eccLen || j >= curtos) tudo.push(b[i]); });

        const n = ver * 4 + 17;
        const mod = Array.from({ length: n }, () => new Array(n).fill(false));
        const fun = Array.from({ length: n }, () => new Array(n).fill(false));
        const setF = (x, y, v) => { mod[y][x] = v; fun[y][x] = true; };

        for (let i = 0; i < n; i++) { setF(6, i, i % 2 === 0); setF(i, 6, i % 2 === 0); }
        const finder = (cx, cy) => {
            for (let dy = -4; dy <= 4; dy++)
                for (let dx = -4; dx <= 4; dx++) {
                    const d = Math.max(Math.abs(dx), Math.abs(dy)), x = cx + dx, y = cy + dy;
                    if (x >= 0 && x < n && y >= 0 && y < n) setF(x, y, d !== 2 && d !== 4);
                }
        };
        finder(3, 3); finder(n - 4, 3); finder(3, n - 4);
        let pos = [];
        if (ver > 1) {
            const na = Math.floor(ver / 7) + 2;
            const passo = ver === 32 ? 26 : Math.ceil((ver * 4 + 4) / (na * 2 - 2)) * 2;
            pos = [6];
            for (let p = n - 7; pos.length < na; p -= passo) pos.splice(1, 0, p);
        }
        pos.forEach((x, i) => pos.forEach((y, j) => {
            if ((i === 0 && j === 0) || (i === 0 && j === pos.length - 1) || (i === pos.length - 1 && j === 0)) return;
            for (let dy = -2; dy <= 2; dy++)
                for (let dx = -2; dx <= 2; dx++) setF(x + dx, y + dy, Math.max(Math.abs(dx), Math.abs(dy)) !== 1);
        }));

        const formato = m => {
            const d = (1 << 3) | m;
            let r = d;
            for (let i = 0; i < 10; i++) r = (r << 1) ^ ((r >>> 9) * 0x537);
            const b = ((d << 10) | r) ^ 0x5412;
            for (let i = 0; i <= 5; i++) setF(8, i, bit(b, i));
            setF(8, 7, bit(b, 6)); setF(8, 8, bit(b, 7)); setF(7, 8, bit(b, 8));
            for (let i = 9; i < 15; i++) setF(14 - i, 8, bit(b, i));
            for (let i = 0; i < 8; i++) setF(n - 1 - i, 8, bit(b, i));
            for (let i = 8; i < 15; i++) setF(8, n - 15 + i, bit(b, i));
            setF(8, n - 8, true);
        };
        formato(0);
        if (ver >= 7) {
            let r = ver;
            for (let i = 0; i < 12; i++) r = (r << 1) ^ ((r >>> 11) * 0x1F25);
            const b = (ver << 12) | r;
            for (let i = 0; i < 18; i++) {
                const a = n - 11 + i % 3, c = Math.floor(i / 3);
                setF(a, c, bit(b, i)); setF(c, a, bit(b, i));
            }
        }

        let k = 0;
        for (let dir = n - 1; dir >= 1; dir -= 2) {
            if (dir === 6) dir = 5;
            for (let v = 0; v < n; v++)
                for (let j = 0; j < 2; j++) {
                    const x = dir - j, y = ((dir + 1) & 2) === 0 ? n - 1 - v : v;
                    if (!fun[y][x] && k < tudo.length * 8) { mod[y][x] = bit(tudo[k >>> 3], 7 - (k & 7)); k++; }
                }
        }

        const mascara = m => {
            for (let y = 0; y < n; y++)
                for (let x = 0; x < n; x++) {
                    let inv;
                    switch (m) {
                        case 0: inv = (x + y) % 2 === 0; break;
                        case 1: inv = y % 2 === 0; break;
                        case 2: inv = x % 3 === 0; break;
                        case 3: inv = (x + y) % 3 === 0; break;
                        case 4: inv = (Math.floor(x / 3) + Math.floor(y / 2)) % 2 === 0; break;
                        case 5: inv = x * y % 2 + x * y % 3 === 0; break;
                        case 6: inv = (x * y % 2 + x * y % 3) % 2 === 0; break;
                        default: inv = ((x + y) % 2 + x * y % 3) % 2 === 0;
                    }
                    if (!fun[y][x] && inv) mod[y][x] = !mod[y][x];
                }
        };
        const penalidade = () => {
            let p = 0;
            const linhas = [], cols = [];
            for (let i = 0; i < n; i++) {
                linhas.push(mod[i].map(v => (v ? '1' : '0')).join(''));
                cols.push(mod.map(l => (l[i] ? '1' : '0')).join(''));
            }
            for (const s of linhas.concat(cols)) {
                const runs = s.match(/0+|1+/g);
                runs.forEach(r => { if (r.length >= 5) p += 3 + r.length - 5; });
                p += 40 * ((s.match(/(?=10111010000)/g) || []).length + (s.match(/(?=00001011101)/g) || []).length);
            }
            for (let y = 0; y < n - 1; y++)
                for (let x = 0; x < n - 1; x++)
                    if (mod[y][x] === mod[y][x + 1] && mod[y][x] === mod[y + 1][x] && mod[y][x] === mod[y + 1][x + 1]) p += 3;
            const escuros = linhas.join('').split('1').length - 1;
            p += Math.floor(Math.abs(escuros * 20 - n * n * 10) / (n * n)) * 10;
            return p;
        };
        let melhor = 0, menor = Infinity;
        for (let m = 0; m < 8; m++) {
            mascara(m); formato(m);
            const p = penalidade();
            if (p < menor) { menor = p; melhor = m; }
            mascara(m);
        }
        mascara(melhor); formato(melhor);
        return mod.map(l => l.map(v => (v ? '1' : '0')).join(''));
    }
    return { codificar };
})();

const CONTATO = { exibicao: '(31) 99720-0734', numero: '31997200734' };

function qrSvg(rows, px) {
    const q = 4, n = rows.length, t = n + q * 2;
    let d = '';
    rows.forEach((linha, y) => {
        let x = 0;
        while (x < n) {
            if (linha[x] === '1') {
                let w = 1;
                while (x + w < n && linha[x + w] === '1') w++;
                d += `M${x + q} ${y + q}h${w}v1h-${w}z`;
                x += w;
            } else x++;
        }
    });
    const wrap = h('div', { class: 'qr', title: 'QR code do WhatsApp do suporte' });
    wrap.innerHTML = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${t} ${t}" width="${px}" height="${px}" shape-rendering="crispEdges" role="img" aria-label="QR code do WhatsApp do suporte"><rect width="${t}" height="${t}" fill="#fff"/><path d="${d}" fill="#000"/></svg>`;
    return wrap;
}

async function copiarTexto(texto) {
    try {
        await navigator.clipboard.writeText(texto);
    } catch (e) {
        const t = document.createElement('textarea');
        t.value = texto;
        document.body.appendChild(t);
        t.select();
        document.execCommand('copy');
        t.remove();
    }
}

function qrWhats(codigo) {
    const p = S.perfil || {};
    const d = { nome: p.nome, responsavel: p.responsavel, email: p.contato };
    const dados = [];
    if (d.nome) dados.push(`Cliente: ${d.nome}`);
    if (d.responsavel) dados.push(`Responsável: ${d.responsavel}`);
    if (d.email) dados.push(`Contato: ${d.email}`);
    const tentativas = [
        { texto: ['Olá, preciso de uma licença do GeneratorJS.', '', ...dados, '', 'Código de solicitação:', codigo].join('\n'), completo: true },
        { texto: [...dados, 'Código:', codigo].join('\n'), completo: true },
        { texto: ['Olá, preciso de uma licença do GeneratorJS.', '', ...dados].join('\n'), completo: false }
    ];
    const base = `https://wa.me/55${CONTATO.numero}?text=`;
    for (const t of tentativas) {
        try { return { rows: QR.codificar(base + encodeURIComponent(t.texto)), completo: t.completo }; } catch (e) { }
    }
    return null;
}

function contatoBloco(codigo) {
    const q = codigo ? qrWhats(codigo) : null;
    return h('div', { class: 'lock-contato' + (q ? ' com-qr' : '') },
        q ? qrSvg(q.rows, 240) : null,
        h('div', { class: 'lock-contato-txt' },
            h('b', { text: 'Suporte pelo WhatsApp' }),
            h('span', { class: 'mono', text: CONTATO.exibicao }),
            h('button', {
                class: 'btn sm',
                onclick: async () => { await copiarTexto(CONTATO.numero); toast('Número copiado.', 'ok'); }
            }, 'Copiar número'),
            q ? h('small', {
                text: q.completo
                    ? 'Escaneie com a câmera do celular: o WhatsApp abre com cliente, responsável e código já escritos.'
                    : 'Escaneie para abrir o WhatsApp. O código é grande demais para o QR: use “Copiar código” e cole na conversa.'
            }) : null));
}

function lockMostrar(el, tela, codigo) {
    const L = S.license;
    const perfil = S.perfil || {};

    if (tela === 'solicitar') {
        const rascunho = { nome: perfil.nome || '', cns: perfil.cns || '', responsavel: perfil.responsavel || '', contato: perfil.contato || '' };
        const campos = {};
        let gerar;
        const campo = (id, rotulo) => {
            const inp = h('input', { type: 'text', autocomplete: 'off', spellcheck: 'false' });
            inp.value = rascunho[id];
            inp.oninput = () => { rascunho[id] = inp.value; };
            inp.onkeydown = e => { if (e.key === 'Enter' && gerar) gerar.click(); };
            campos[id] = inp;
            return h('div', { class: 'field' }, h('label', { text: rotulo }), inp);
        };
        gerar = h('button', {
            class: 'btn primary',
            onclick: async () => {
                if (!rascunho.nome.trim()) {
                    toast('Informe o nome do cliente.', 'err');
                    campos.nome.focus();
                    return;
                }
                try {
                    S.perfil = await call('profile.save', rascunho);
                    renderAccountChip();
                    const r = await call('license.request', {
                        nome: S.perfil.nome, cns: S.perfil.cns,
                        responsavel: S.perfil.responsavel, email: S.perfil.contato
                    });
                    lockMostrar(el, 'codigo', r.code);
                } catch (err) {
                    toast(err.message, 'err');
                }
            }
        }, icon('shield', 'sm'), 'Gerar código');
        const daLicenca = L && L.nome ? h('button', {
            class: 'btn',
            onclick: () => {
                const r = L.responsavel || {};
                const dados = { nome: L.nome, cns: L.cns, responsavel: r.nome, contato: r.email };
                for (const [k, v] of Object.entries(dados)) {
                    if (!v) continue;
                    rascunho[k] = v;
                    campos[k].value = v;
                }
            }
        }, 'Usar dados da licença') : null;
        el.replaceChildren(h('div', { class: 'lock-card lock-form' },
            h('h2', { text: 'Solicitar licença' }),
            h('p', { text: 'Confira os dados do cadastro. Eles ficam salvos na tela Conta e são usados no pedido. O código gerado identifica este computador e deve ser enviado ao fornecedor.' }),
            campo('nome', 'Nome do cliente *'),
            h('div', { class: 'lock-grid' }, campo('cns', 'Documento (CNPJ, CNS...)'), campo('responsavel', 'Responsável')),
            campo('contato', 'E-mail ou telefone de contato'),
            h('div', { class: 'lock-actions' },
                h('button', { class: 'btn', onclick: () => lockMostrar(el, 'inicio') }, 'Voltar'),
                daLicenca,
                gerar)));
        (rascunho.nome ? gerar : campos.nome).focus();
        return;
    }

    if (tela === 'codigo') {
        const saida = h('textarea', { rows: 5, class: 'mono' });
        saida.readOnly = true;
        saida.value = codigo;
        el.replaceChildren(h('div', { class: 'lock-card lock-form' },
            h('h2', { text: 'Código de solicitação' }),
            h('p', { text: 'Copie o código e envie ao fornecedor pelo WhatsApp. Quando receber o arquivo .lic, volte aqui e use “Importar licença”.' }),
            saida,
            h('div', { class: 'lock-actions' },
                h('button', {
                    class: 'btn primary',
                    onclick: async () => {
                        saida.select();
                        try { await navigator.clipboard.writeText(saida.value); } catch (e) { document.execCommand('copy'); }
                        toast('Código copiado.', 'ok');
                    }
                }, icon('save', 'sm'), 'Copiar código'),
                h('button', {
                    class: 'btn',
                    onclick: async () => {
                        const nome = 'solicitacao-' + ((perfil.nome || 'cliente').replace(/[^\w\-]+/g, '_').slice(0, 40)) + '.req';
                        try {
                            const p = await call('license.saveRequest', { name: nome, content: codigo });
                            if (p) toast('Solicitação salva. Envie o arquivo ao fornecedor.', 'ok');
                        } catch (err) { toast(err.message, 'err'); }
                    }
                }, 'Salvar arquivo (.req)')),
            h('div', { class: 'lock-actions' },
                h('button', { class: 'btn sm', onclick: () => lockMostrar(el, 'solicitar') }, 'Editar dados'),
                h('button', { class: 'btn sm', onclick: () => lockMostrar(el, 'inicio') }, 'Já tenho a licença')),
            contatoBloco(codigo)));
        saida.focus();
        saida.select();
        return;
    }

    el.replaceChildren(h('div', { class: 'lock-card' },
        h('div', { class: 'lock-ico' }, icon('shield', 'lg')),
        h('h2', { text: 'Licença do cliente necessária' }),
        h('p', { text: (L && L.message) || 'Nenhuma licença do cliente importada.' }),
        h('p', { class: 'muted', text: 'Importe o arquivo .lic enviado pelo fornecedor ou gere um código de solicitação para pedir uma nova licença. Até lá, nenhuma tela pode ser usada ou editada.' }),
        h('div', { class: 'lock-actions' },
            h('button', { class: 'btn primary', onclick: importLicense }, icon('save', 'sm'), 'Importar licença'),
            h('button', { class: 'btn', onclick: () => lockMostrar(el, 'solicitar') }, icon('shield', 'sm'), 'Gerar código de solicitação')),
        contatoBloco()));
}

const CONTA_CAMPOS = ['nome', 'cns', 'responsavel', 'cargo', 'contato'];
let CT = null;
let contaAba = 'cadastro';

const brData = d => (d ? d.split('-').reverse().join('/') : '');

function iniciais(nome) {
    const w = String(nome || '').split(/\s+/).filter(x => /[\p{L}\p{N}]/u.test(x));
    if (!w.length) return '';
    return (w.length === 1 ? w[0].slice(0, 2) : w[0][0] + w[w.length - 1][0]).toUpperCase();
}

async function carregarPerfil() {
    try {
        return await call('profile.get');
    } catch {
        return S.perfil;
    }
}

function renderAccountChip() {
    const p = S.perfil;
    const chip = $('#accountChip');
    chip.classList.toggle('active', S.view === 'conta');
    chip.replaceChildren(
        h('span', { class: 'avatar' }, iniciais(p.nome) || icon('user', 'sm')),
        h('span', { class: 'acc-txt' },
            h('b', { text: 'Minha conta' }),
            h('small', { text: p.nome || 'Complete o cadastro' })));
    chip.onclick = () => go('conta');
}

const contaSujo = () => CONTA_CAMPOS.some(k => (CT.draft[k] || '').trim() !== (S.perfil[k] || '').trim());

function contaAtualizar() {
    const sujo = contaSujo();
    CT.aviso.hidden = !sujo;
    CT.pontoAba.hidden = !sujo;
    CT.desfazer.disabled = !sujo;
    CT.salvar.disabled = !sujo;
}

function contaUsarLicenca() {
    const L = S.license || {};
    const r = L.responsavel || {};
    const dados = { nome: L.nome, cns: L.cns, responsavel: r.nome, cargo: r.cargo, contato: r.email };
    for (const [k, v] of Object.entries(dados)) {
        if (!v) continue;
        CT.draft[k] = v;
        CT.inputs[k].value = v;
    }
    contaAtualizar();
}

async function salvarConta() {
    if (!CT || !contaSujo()) return;
    const d = CT.draft;
    if (!d.nome.trim()) {
        toast('Informe o nome do cliente.', 'err');
        CT.inputs.nome.focus();
        return;
    }
    try {
        S.perfil = await call('profile.save', {
            nome: d.nome, cns: d.cns, responsavel: d.responsavel, cargo: d.cargo, contato: d.contato
        });
        renderAccountChip();
        renderConta();
        toast('Conta salva.', 'ok');
    } catch (err) {
        toast(err.message, 'err');
    }
}

function renderConta() {
    const p = S.perfil;
    const L = S.license || {};
    const draft = {};
    CONTA_CAMPOS.forEach(k => { draft[k] = p[k] || ''; });
    CT = { draft, inputs: {} };

    const val = v => (v || v === 0 ? h('span', { text: String(v) }) : h('span', { class: 'muted', text: '—' }));
    const linha = (k, v, mono) => h('div', { class: 'lv-row' }, h('span', { class: 'k', text: k }),
        h('span', { class: 'v' + (mono ? ' mono' : '') }, v instanceof Node ? v : val(v)));
    const card = (titulo, ico, ...filhos) => h('div', { class: 'card lv-card' }, h('h3', {}, icon(ico, 'sm'), titulo), ...filhos);

    const campo = (id, rotulo, classe) => {
        const inp = h('input', { type: 'text', autocomplete: 'off', spellcheck: 'false' });
        inp.value = draft[id];
        inp.oninput = () => { draft[id] = inp.value; contaAtualizar(); };
        inp.onkeydown = e => { if (e.key === 'Enter') salvarConta(); };
        CT.inputs[id] = inp;
        return h('div', { class: 'field ' + (classe || '') }, h('label', { text: rotulo }), inp);
    };

    CT.aviso = h('span', { class: 'badge warn', text: 'alterações não salvas', hidden: true });
    CT.desfazer = h('button', { class: 'btn', onclick: renderConta }, 'Desfazer');
    CT.salvar = h('button', { class: 'btn primary', onclick: salvarConta }, icon('save', 'sm'), 'Salvar');

    // Identificador do cliente: gerado ao solicitar a licenca, unico e imutavel (somente leitura).
    const idCliente = p.clienteId || '';
    const inpId = h('input', { type: 'text', readonly: true, spellcheck: 'false', class: 'mono', placeholder: 'Gerado na 1ª solicitação de licença', title: 'Chave única do cadastro: não se repete e não muda ao editar os dados.' });
    inpId.value = idCliente;
    inpId.onfocus = () => inpId.select();
    const campoId = h('div', { class: 'field wide' },
        h('label', { text: 'Identificador do cliente' }),
        h('div', { class: 'ct-id-row' }, inpId,
            h('button', { class: 'btn sm', type: 'button', disabled: !idCliente, title: 'Copiar identificador', onclick: () => copy(idCliente) }, icon('copy', 'sm'))));

    const formulario = card('Dados do cadastro', 'user',
        h('div', { class: 'ct-grid' },
            campoId,
            campo('nome', 'Nome do cliente *', 'wide'),
            campo('cns', 'Documento (CNPJ, CNS...)'),
            campo('responsavel', 'Responsável'),
            campo('cargo', 'Cargo'),
            campo('contato', 'E-mail ou telefone de contato')),
        h('p', { class: 'hint', text: 'Ficam salvos neste computador e preenchem o pedido de licença.' }),
        h('div', { class: 'ct-actions' },
            L.nome ? h('button', { class: 'btn', onclick: contaUsarLicenca }, icon('shield', 'sm'), 'Usar dados da licença') : null,
            h('span', { class: 'spacer' }),
            CT.desfazer,
            CT.salvar));
    formulario.querySelector('h3').append(CT.aviso);

    const temas = [['matrix', 'Matrix (verde)'], ['grafite', 'Grafite'], ['classico', 'Clássico']];
    const seletorTema = h('select', { id: 'theme', onchange: e => applyTheme(e.target.value) },
        ...temas.map(([v, t]) => h('option', { value: v, text: t })));
    seletorTema.value = document.documentElement.dataset.theme || 'matrix';
    const info = S.info || {};
    const linhaInfo = (k, v) => h('div', { class: 'lv-row' }, h('span', { class: 'k', text: k }),
        h('span', { class: 'v mono', text: v || '—' }));
    const archTxt = info.arquitetura === 'x86' ? 'x86 (32 bits)' : info.arquitetura === 'x64' ? 'x64 (64 bits)' : '';
    const acesso = (S.providers || []).find(x => x.key === 'access');
    const execucao = card('Execução', 'info',
        linhaInfo('Arquitetura do aplicativo', archTxt),
        linhaInfo('Sistema operacional', info.sistema64 === undefined ? '' : info.sistema64 ? '64 bits' : '32 bits'),
        linhaInfo('Microsoft Access', acesso ? (acesso.enabled === false ? 'Indisponível (requer x86)' : 'Disponível') : ''));

    const exemploSql = 'SELECT t.[Nome], t.[Cidade] FROM [Clientes] t WHERE t.[Ativo] = ? AND t.[Cidade] LIKE ? ORDER BY t.[Nome] ASC';
    const exemplo = h('div', { style: 'margin-top:12px' });
    const atualizarExemplo = () => {
        exemplo.replaceChildren(h('div', { class: 'muted', style: 'font-size:12px;margin-bottom:6px', text: 'Exemplo' }),
            codeBlock(highlightSql(formatarSql(exemploSql)), true));
        if (G.el && G.el.panel && G.preview) renderGerarTabs();
    };
    const opcoesSql = (id, rotulo, chave, padrao, itens) => {
        const sel = h('select', { id, onchange: () => { prefs[chave] = sel.value; atualizarExemplo(); } },
            ...itens.map(([v, t]) => h('option', { value: v, text: t })));
        sel.value = prefs[chave] || padrao;
        return h('div', { class: 'field', style: 'margin:0;min-width:220px;flex:1' }, h('label', { for: id, text: rotulo }), sel);
    };
    atualizarExemplo();
    const aparencia = card('Aparência', 'star',
        h('div', { class: 'field', style: 'margin:0 0 14px;max-width:320px' }, h('label', { for: 'theme', text: 'Tema' }), seletorTema),
        h('div', { style: 'display:flex;gap:12px;flex-wrap:wrap' },
            opcoesSql('sqlCaixa', 'Letras do SQL', 'sqlCaixa', 'normal', [['normal', 'Normal (como gerado)'], ['upper', 'MAIÚSCULAS'], ['lower', 'minúsculas']]),
            opcoesSql('sqlFormato', 'Formato do SQL', 'sqlFormato', 'linha', [['linha', 'Uma linha'], ['linhas', 'Organizado em linhas']])),
        exemplo);

    const lic = licenseView();
    const cabecalho = h('div', { class: 'lv ct-head' }, ...lic.resumo.filter(Boolean));
    cabecalho.hidden = !cabecalho.children.length;
    const paineis = {
        cadastro: h('div', { class: 'lv ct-panel' }, formulario),
        licenca: h('div', { class: 'lv ct-panel' }, lic.detalhe, contaHistoricoPainel()),
        aplicativo: h('div', { class: 'lv ct-panel' }, execucao, aparencia)
    };
    CT.pontoAba = h('span', { class: 'badge warn', text: '!', hidden: true, title: 'Alterações não salvas' });
    const abas = [
        ['cadastro', 'Cadastro', 'user'],
        ['licenca', 'Licença', 'shield'],
        ['aplicativo', 'Aplicativo', 'info']
    ];
    const botoes = {};
    const mostrar = k => {
        contaAba = k;
        for (const [id, painel] of Object.entries(paineis)) {
            painel.hidden = id !== k;
            botoes[id].classList.toggle('on', id === k);
        }
        if (k === 'licenca') contaHistoricoCarregar();
    };
    const barra = h('div', { class: 'tabs' }, ...abas.map(([k, titulo, ico]) => {
        botoes[k] = h('button', { class: 'tab', type: 'button', onclick: () => mostrar(k) },
            icon(ico, 'sm'), titulo, k === 'cadastro' ? CT.pontoAba : null);
        return botoes[k];
    }));
    $('#view-conta').replaceChildren(h('div', { class: 'ct' }, cabecalho, barra, ...Object.values(paineis)));
    mostrar(contaAba);
    contaAtualizar();
}

const CH = { itens: null, busca: '', painel: null };

const dataBr = d => (d ? String(d).slice(0, 10).split('-').reverse().join('/') : '');
const moedaBr = v => (v == null ? '—' : Number(v).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' }));
const licHistStatus = s => ({
    ativa: ['ok', 'Ativa'],
    expirada: ['err', 'Expirada'],
    futura: ['warn', 'Futura'],
    substituida: ['', 'Substituída']
}[s] || ['', s || '—']);

const licHistPagamento = x => ({
    isento: ['', 'Isento'],
    pago: ['ok', 'Pago'],
    pendente: ['warn', 'Pendente'],
    atraso: ['err', 'Em atraso']
}[x.pagamento] || null);

function licHistDescricao(x) {
    const comp = x.competencia ? ` · competência ${x.competencia.split('-').reverse().join('/')}` : '';
    return (x.tipoServico || 'Licença de uso') + comp;
}

function licHistVigencia(x) {
    const ini = dataBr(x.validoDe || x.emitidoEm);
    const fim = dataBr(x.validade);
    if (!ini && !fim) return 'Sem vigência definida';
    return `${ini || '—'} a ${fim || '—'}` + (x.dias ? ` · ${x.dias} dia(s)` : '');
}

function contaHistoricoPainel() {
    CH.painel = h('div', { class: 'hl' });
    return CH.painel;
}

async function contaHistoricoCarregar() {
    if (!CH.painel) return;
    try {
        CH.itens = await call('license.history');
    } catch (err) {
        CH.itens = [];
        toast(err.message, 'err');
    }
    contaHistoricoDesenhar();
}

function contaHistoricoDesenhar() {
    const box = CH.painel;
    if (!box) return;
    const itens = CH.itens || [];
    if (!itens.length) {
        box.replaceChildren(h('div', { class: 'empty card' }, icon('history', 'lg'),
            h('h2', { text: 'Nenhuma licença registrada' }),
            h('p', { text: 'Cada licença (.lic) importada passa a aparecer aqui, com vigência, valor e situação.' })));
        return;
    }
    const corpo = h('tbody');
    const contagem = h('span', { class: 'muted' });
    const pintar = () => {
        const q = CH.busca.trim().toLowerCase();
        const lista = !q ? itens : itens.filter(x => [
            licHistDescricao(x), licHistVigencia(x), x.nome, x.cns, x.tipoServico, licHistStatus(x.status)[1], (licHistPagamento(x) || [])[1],
            dataBr(x.emitidoEm), moedaBr(x.valorMensal), (x.prestadora || {}).nome
        ].join(' ').toLowerCase().includes(q));
        contagem.textContent = q ? `${lista.length} de ${itens.length}` : `${itens.length} registro(s)`;
        if (!lista.length) {
            corpo.replaceChildren(h('tr', {}, h('td', { colspan: 5, class: 'hl-vazio', text: 'Nenhum contrato encontrado para essa busca.' })));
            return;
        }
        corpo.replaceChildren(...lista.map(x => {
            const [cls, rotulo] = licHistStatus(x.status);
            const pg = licHistPagamento(x);
            return h('tr', {},
                h('td', { class: 'mono', text: dataBr(x.emitidoEm || x.importadoEm) }),
                h('td', { class: 'hl-desc' }, h('b', { text: licHistDescricao(x) }), h('small', { class: 'muted', text: licHistVigencia(x) })),
                h('td', { class: 'hl-val' }, h('span', { text: moedaBr(x.valorMensal) }),
                    x.valorMensalFuturo != null ? h('small', { class: 'muted', text: `futuro ${moedaBr(x.valorMensalFuturo)}` }) : null),
                h('td', { class: 'hl-st' }, h('span', { class: 'badge ' + (pg ? pg[0] : cls), text: pg ? pg[1] : rotulo }),
                    pg ? h('small', { class: 'muted', text: 'Licença ' + rotulo.toLowerCase() }) : null),
                h('td', { class: 'hl-doc' }, h('button', {
                    class: 'btn ghost icon', type: 'button', title: 'Ver detalhes do contrato',
                    onclick: () => contaHistoricoDetalhe(x)
                }, icon('file', 'sm'))));
        }));
    };
    const busca = h('input', {
        type: 'text', placeholder: 'Buscar…', 'aria-label': 'Buscar no histórico', value: CH.busca,
        oninput: () => { CH.busca = busca.value; pintar(); }
    });
    pintar();
    box.replaceChildren(h('div', { class: 'card hl-card' },
        h('div', { class: 'hl-top' },
            h('h3', {}, icon('history', 'sm'), 'Histórico de contratos de licença'),
            h('div', { class: 'hl-tools' }, contagem,
                h('label', { class: 'hl-search' }, icon('search', 'sm'), busca))),
        h('div', { class: 'table-wrap', style: 'max-height:none' }, h('table', { class: 't' },
            h('thead', {}, h('tr', {}, ...['Data', 'Descrição', 'Valor', 'Status', ''].map(x => h('th', { text: x })))),
            corpo))));
}

function contaHistoricoDetalhe(x) {
    const dlg = $('#dlgLic');
    const val = v => (v ? h('span', { text: v }) : h('span', { class: 'muted', text: '—' }));
    const row = (k, v, mono) => h('div', { class: 'lv-row' }, h('span', { class: 'k', text: k }),
        h('span', { class: 'v' + (mono ? ' mono' : '') }, val(v)));
    const [cls, rotulo] = licHistStatus(x.status);
    const pg = licHistPagamento(x);
    const prest = x.prestadora || {};
    const ids = x.layouts || [];
    dlg.replaceChildren(
        h('div', { class: 'dlg-head' }, h('h2', { text: 'Contrato de licença' }),
            h('button', { class: 'btn ghost icon', type: 'button', onclick: () => dlg.close() }, icon('x'))),
        h('div', { class: 'dlg-body' },
            h('div', { class: 'hl-det-top' }, h('b', { text: licHistDescricao(x) }), h('span', { class: 'badge ' + (pg ? pg[0] : cls), text: pg ? pg[1] : rotulo })),
            row('Cliente', x.nome), row('CNS / CNPJ', x.cns, true),
            row('Tipo de serviço', x.tipoServico),
            row('Valor mensal', x.valorMensal != null ? moedaBr(x.valorMensal) : ''),
            row('Valor mensal futuro', x.valorMensalFuturo != null ? moedaBr(x.valorMensalFuturo) : ''),
            row('Situação do pagamento', pg ? pg[1] : ''), row('Vencimento', dataBr(x.vencimentoPagamento)), row('Pago em', dataBr(x.pagoEm)),
            row('Situação da licença', rotulo),
            row('Solicitada em', dataBr(x.solicitadoEm)), row('Emitida em', dataBr(x.emitidoEm)),
            row('Vigência', licHistVigencia(x)),
            row('Competência', x.competencia ? x.competencia.split('-').reverse().join('/') : ''),
            row('Prestadora', prest.nome), row('CNPJ da prestadora', prest.cnpj, true), row('Responsável', prest.responsavel),
            row('Registrada neste computador em', dataBr(x.importadoEm)),
            h('div', { class: 'lbl', style: 'margin:12px 0 6px', text: `Modelos contratados (${ids.length})` }),
            ids.length
                ? h('div', { class: 'lv-models' }, ...ids.map(id => {
                    const lay = layoutById(id);
                    return h('div', { class: 'lv-model' }, h('div', { class: 'ic' }, icon(lay ? 'check' : 'alert', 'sm')),
                        h('div', {}, h('b', { text: lay ? lay.name : id }), h('div', { class: 'mono muted', text: id })));
                }))
                : h('div', { class: 'muted', text: 'Nenhum modelo liberado por esta licença.' })),
        h('div', { class: 'dlg-foot' }, h('div', { class: 'spacer' }),
            h('button', { class: 'btn', type: 'button', onclick: () => dlg.close() }, 'Fechar')));
    dlg.showModal();
}

function licenseView() {
    const L = S.license;
    if (!L) return { resumo: [], detalhe: [] };
    const br = d => (d ? d.split('-').reverse().join('/') : '');
    const val = v => (v ? h('span', { text: v }) : h('span', { class: 'muted', text: '—' }));
    const row = (k, v, mono) => h('div', { class: 'lv-row' }, h('span', { class: 'k', text: k }),
        h('span', { class: 'v' + (mono ? ' mono' : '') }, val(v)));
    const card = (titulo, ico, ...linhas) => h('div', { class: 'card lv-card' },
        h('h3', {}, icon(ico, 'sm'), titulo), ...linhas);

    const ok = !!L.valid;
    const restantes = L.diasRestantes;
    const contratados = L.diasContratados || 0;
    const vencendo = ok && !L.bypass && restantes != null && restantes <= 30;
    const tom = L.bypass ? 'warn' : !ok ? 'err' : vencendo ? 'warn' : 'ok';
    const estado = L.bypass ? 'Modo desenvolvimento' : !ok ? 'Sem licença válida' : vencendo ? 'Licença válida · vence em breve' : 'Licença válida';

    let aviso = null;
    if (!ok || L.bypass) aviso = h('div', { class: 'lv-alert ' + tom }, icon(L.bypass ? 'info' : 'alert'), h('span', { text: L.message }));
    else if (vencendo) aviso = h('div', { class: 'lv-alert warn' }, icon('alert'),
        h('span', { text: restantes === 0 ? 'A licença vence hoje. Solicite a renovação ao fornecedor.' : `A licença vence em ${restantes} dia(s). Solicite a renovação ao fornecedor.` }));

    const stat = (rotulo, valor, nota, cls) => h('div', { class: 'lv-stat card' },
        h('span', { class: 'n ' + (cls || ''), text: valor }), h('span', { class: 'r', text: rotulo }), nota ? h('span', { class: 'nt', text: nota }) : null);
    const stats = h('div', { class: 'lv-stats' },
        stat('Dias contratados', contratados > 0 ? String(contratados) : '—', contratados > 0 ? '' : 'sem prazo definido'),
        stat('Dias restantes', restantes != null ? String(restantes) : '—', restantes != null ? 'contando hoje' : 'sem validade', vencendo ? 'warn' : ''),
        stat('Dias de uso', String(L.diasDeUso || 0), L.primeiroAcesso ? `desde ${br(L.primeiroAcesso)}` : ''),
        stat('Último acesso', L.ultimoAcesso ? br(L.ultimoAcesso) : '—', ''));

    let barra = null;
    if (contratados > 0 && restantes != null) {
        const pct = Math.max(0, Math.min(100, Math.round(restantes / contratados * 100)));
        barra = h('div', { class: 'card lv-prog' },
            h('div', { class: 'lv-prog-top' },
                h('b', { text: 'Tempo restante da licença' }),
                h('span', { class: 'muted', text: `${restantes} de ${contratados} dia(s) · ${pct}%` })),
            h('div', { class: 'lv-bar ' + (vencendo ? 'warn' : 'ok'), role: 'progressbar', 'aria-valuenow': pct, 'aria-valuemin': 0, 'aria-valuemax': 100 },
                h('i', { style: `width:${pct}%` })),
            h('div', { class: 'lv-prog-ends' }, h('span', { text: br(L.validoDe || L.emitidoEm) }), h('span', { text: br(L.validade) })));
    }

    const prest = L.prestadora || {};
    const detalhes = h('div', { class: 'lv-grid' },
        card('Datas', 'history', row('Solicitada em', br(L.solicitadoEm)), row('Emitida em', br(L.emitidoEm)),
            row('Válida de', br(L.validoDe)), row('Válida até', br(L.validade)),
            row('Competência', L.competencia ? L.competencia.split('-').reverse().join('/') : '')),
        card('Emitida por', 'star', row('Prestadora', prest.nome), row('CNPJ', prest.cnpj, true), row('Responsável', prest.responsavel),
            row('Tipo de serviço', L.tipoServico)));

    const ids = L.layouts || [];
    const modelos = h('div', { class: 'card lv-card' },
        h('h3', {}, icon('layout', 'sm'), `Modelos contratados (${ids.length})`),
        ids.length
            ? h('div', { class: 'lv-models' }, ...ids.map(id => {
                const lay = layoutById(id);
                return h('div', { class: 'lv-model' },
                    h('div', { class: 'ic' }, icon(lay ? 'check' : 'alert', 'sm')),
                    h('div', {}, h('b', { text: lay ? lay.name : id }), h('div', { class: 'mono muted', text: id })),
                    h('span', { class: 'badge ' + (lay ? 'ok' : 'warn'), text: lay ? 'liberado' : 'XML não encontrado' }));
            }))
            : h('div', { class: 'muted', text: 'Nenhum modelo liberado por esta licença.' }));

    return { resumo: [aviso, stats, barra], detalhe: [detalhes, modelos] };
}

async function importLicense() {
    try {
        const veioDoBloqueio = !!document.getElementById('lockScreen');
        const r = await call('license.import');
        if (!r) return;
        S.license = r;
        S.layouts = await call('layouts.list');
        S.profiles = await call('profiles.list');
        S.layoutId = null;
        S.layoutDetail = null;
        applyLicenseLock();
        buildNav();
        refreshGerarSelects();
        renderConexoes();
        renderLayouts();
        if (S.view === 'conta') renderConta();
        if (r.valid && veioDoBloqueio) go('gerar');
        toast(`Licença de “${r.nome}” importada: ${S.layouts.length} modelo(s) liberado(s).`, 'ok');
    } catch (err) {
        toast(err.message, 'err');
    }
}

async function reloadLayouts() {
    S.layouts = await call('layouts.reload');
    S.layoutDetail = null;
    buildNav();
    refreshGerarSelects();
    renderLayouts();
    toast('Layouts recarregados.', 'ok');
}

async function importLayout() {
    try {
        const l = await call('layouts.import');
        if (!l) return;
        S.layouts = await call('layouts.list');
        S.layoutId = l.id;
        S.layoutDetail = null;
        buildNav();
        refreshGerarSelects();
        renderLayouts();
        toast(`Layout “${l.name}” importado.`, 'ok');
    } catch (err) {
        toast(err.message, 'err');
    }
}

async function loadHistory() {
    try {
        S.history = await call('history.list');
    } catch {
        S.history = [];
    }
    const root = $('#view-historico');
    if (!S.history.length) {
        root.replaceChildren(h('div', {
            class: 'empty card'
        }, icon('history', 'lg'), h('h2', {
            text: 'Nada por aqui ainda'
        }), h('p', {
            text: 'As execuções aparecem aqui depois de “Gerar JSON”.'
        })));
        return;
    }
    const stBadge = s => h('span', {
        class: 'badge ' + (s === 'ok' ? 'ok' : s === 'cancelled' ? 'warn' : 'err'),
        text: s === 'ok' ? 'ok' : s === 'cancelled' ? 'cancelado' : 'erro'
    });
    root.replaceChildren(h('div', {
        class: 'table-wrap',
        style: 'max-height:none'
    }, h('table', {
        class: 't'
    },
        h('thead', {}, h('tr', {}, ...['Quando', 'Status', 'Layout', 'Conexão', 'Modo', 'Registros', 'Tempo', 'Arquivos'].map(x => h('th', {
            text: x
        })))),
        h('tbody', {}, ...S.history.map(r => h('tr', {},
            h('td', {
                text: fmtDate(r.startedAt)
            }), h('td', {}, stBadge(r.status)), h('td', {
                text: r.layoutName
            }), h('td', {
                text: r.profileName
            }),
            h('td', {
                text: r.mode === 'virtual' ? 'virtual' : 'arquivos'
            }), h('td', {
                class: 'mono',
                text: nf(r.rows)
            }), h('td', {
                class: 'mono',
                text: fmtMs(r.elapsedMs)
            }),
            h('td', {}, r.files && r.files.length ? h('button', {
                class: 'btn sm',
                onclick: () => call('shell.open', {
                    path: r.files[0].path
                }).catch(e => toast(e.message, 'err'))
            }, icon('folder', 'sm'), `${r.files.length}`) : h('span', {
                class: 'muted',
                text: r.message ? r.message.slice(0, 40) : '—'
            }))))))));
}

async function clearHistory() {
    if (!(await askConfirm('Limpar histórico', 'Apaga apenas o registro das execuções (os arquivos gerados são mantidos).', 'Limpar'))) return;
    await call('history.clear');
    loadHistory();
}

async function loadProfiles() {
    S.profiles = await call('profiles.list');
    buildNav();
    renderConexoes();
    refreshGerarSelects();
}

function fecharSplash() {
    const sp = $('#splash');
    if (!sp) return;
    sp.classList.add('done');
    setTimeout(() => sp.remove(), 250);
}

async function init() {
    if (window.chrome && window.chrome.webview) bridge = realBridge();
    else {
        await new Promise(res => {
            const s = document.createElement('script');
            s.src = 'mock.js';
            s.onload = res;
            document.head.appendChild(s);
        });
        bridge = window.__mockBridge(emit);
    }
    [S.info, S.providers, S.license, S.perfil] = await Promise.all([
        call('app.info'),
        call('providers.list'),
        call('license.get'),
        carregarPerfil()
    ]);
    $('#ver').textContent = S.info.version;
    const liberado = !!(S.license && S.license.valid);
    [S.layouts, S.profiles] = liberado
        ? await Promise.all([call('layouts.list'), call('profiles.list')])
        : [[], []];
    applyTheme(prefs.theme || 'matrix');
    buildNav();
    buildGerar();
    refreshGerarSelects();
    renderConexoes();
    renderLayouts();
    go(prefs.view && VIEWS[prefs.view] ? prefs.view : 'gerar');
    applyLicenseLock();
    fecharSplash();
    if (liberado && G.el.layout.value) refreshFilterColumns();
    if (liberado && S.info.layoutErrors && S.info.layoutErrors.length) toast('Layouts ignorados: ' + S.info.layoutErrors.join(' | '), 'err');
}

document.addEventListener('keydown', e => {
    if (e.ctrlKey && e.key === 'Enter' && S.view === 'gerar' && !G.running && S.license && S.license.valid) doRun();
});

init().catch(err => {
    fecharSplash();
    document.body.prepend(h('pre', {
        style: 'color:#f43f5e;padding:20px',
        text: 'Falha ao iniciar: ' + err.message
    }));
});