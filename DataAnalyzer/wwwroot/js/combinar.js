/* ============================================================================
   COMBINAR — duas funções que trabalham sobre as ABAS abertas do DataAnalyzer
   ----------------------------------------------------------------------------
   1) Mesclar consultas (como o "Mesclar consultas" do Power Query): junta a aba atual com outra aba aberta
      por uma ou mais colunas-chave. Tipos: interna, esquerda, direita, completa e anti (só quem não casou).
      O resultado abre numa aba NOVA ("derivada"): dá para ver na grade, usar no cubo e exportar.
   2) Exportar abas para Excel: grava TODAS as abas escolhidas num único .xlsx, uma planilha por aba
      (e uma planilha a mais para cada "aba interna" criada em Colunas › Mover para aba).

   Tudo roda no navegador, sem mexer no C#: os dados vêm de 'cubo.dados' (todas as linhas, já corrigidas) e o
   .xlsx é montado aqui mesmo (zip + OOXML), sem bibliotecas externas.
   Respeita o que a pessoa vê na grade: colunas removidas/ocultas, nomes novos, linhas removidas e formatos.
   ========================================================================== */
window.Combinar = function (ctx) {
  'use strict';
  const { S, A, esc, ic, IC, toast, openModal, closeModal, rbB, rbG, rbC, abaNova, vazioAba, novoProc } = ctx;

  Object.assign(IC, {
    merge: '<circle cx="9" cy="12" r="6"/><circle cx="15" cy="12" r="6"/>',
    xlsx: '<rect x="4" y="3" width="16" height="18" rx="2"/><path d="M8 8l6 8M14 8l-6 8"/>',
  });

  const SEP = '\u001f', MAX_LIN_XLSX = 1048575;
  const abaNome = e => (e.atual.nome || 'Sem nome');
  const estado = i => i === S.ai ? { atual: S.atual, preview: S.preview, lay: S.lay } : S.abas[i].snap;
  const semAcento = s => String(s ?? '').normalize('NFD').replace(/[\u0300-\u036f]/g, '');
  const n0 = n => Number(n).toLocaleString('pt-BR');

  /* ------------------------------------------------------------------ o que a pessoa vê em cada aba */
  /* colunas visíveis (sem removidas/ocultas), com nome exibido e "aba interna" */
  function colunasVisiveis(e) {
    const pv = e.preview, lay = e.lay || {}; if (!pv) return [];
    const rem = new Set([...(lay.removidas || []), ...(lay.ocultas || [])]);
    return pv.colunas.map((c, k) => ({ id: c, k, nome: (lay.nomes || {})[c] || c, aba: (lay.aba || {})[c] || '', fmt: (lay.fmt || {})[c] || '' })).filter(c => !rem.has(c.id));
  }
  /* todas as linhas da aba (via 'cubo.dados'); cai na prévia quando não dá. Aplica linhas removidas / usadas como cabeçalho. */
  async function lerAba(i) {
    const e = estado(i), proc = e.atual, pv = e.preview, lay = e.lay || {};
    let colunas, linhas, indices, parcial = false;
    if (proc.derivado) { const src = pv.completo || pv; colunas = src.colunas; linhas = src.corrigido; indices = src.indices; }
    else if (proc.origem && proc.origem.conexaoId) {
      try {
        const r = await window.Bridge.call('cubo.dados', { processo: proc, limite: 2147483647, somenteCorrigido: true });
        colunas = r.colunas || (pv && pv.colunas); linhas = r.corrigido; indices = r.indices;
      } catch (err) {
        if (!pv) throw new Error(`Não consegui ler “${abaNome(e)}”: ${err && err.message || 'erro desconhecido'}`);
        colunas = pv.colunas; linhas = pv.corrigido; indices = pv.indices; parcial = true;
      }
    } else if (pv) { colunas = pv.colunas; linhas = pv.corrigido; indices = pv.indices; }
    else return null;
    const fora = new Set([...(lay.linhasRem || []), ...(lay.cabLinhas || [])]);
    if (fora.size) linhas = linhas.filter((_, k) => !fora.has(indices ? indices[k] : k));
    const rem = new Set([...(lay.removidas || []), ...(lay.ocultas || [])]);
    const cols = colunas.map((c, k) => ({ id: c, k, nome: (lay.nomes || {})[c] || c, aba: (lay.aba || {})[c] || '', fmt: (lay.fmt || {})[c] || '' })).filter(c => !rem.has(c.id));
    return { nome: abaNome(e), cols, linhas, parcial };
  }

  /* ================================================================== 2) XLSX */
  const CRC = (() => { const t = new Uint32Array(256); for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xEDB88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; } return t; })();
  const crc32 = u8 => { let c = 0xFFFFFFFF; for (let i = 0; i < u8.length; i++) c = CRC[(c ^ u8[i]) & 255] ^ (c >>> 8); return (c ^ 0xFFFFFFFF) >>> 0; };
  async function deflar(u8) {
    if (typeof CompressionStream === 'undefined') return null;
    try { const cs = new CompressionStream('deflate-raw'), w = cs.writable.getWriter(); w.write(u8); w.close(); return new Uint8Array(await new Response(cs.readable).arrayBuffer()); } catch (e) { return null; }
  }
  /* zip mínimo: arquivos = [{ nome, dados: Uint8Array }] */
  async function zip(arquivos) {
    const enc = new TextEncoder(), partes = [], central = []; let off = 0;
    for (const a of arquivos) {
      const nome = enc.encode(a.nome), crc = crc32(a.dados); let comp = await deflar(a.dados), metodo = 8;
      if (!comp || comp.length >= a.dados.length) { comp = a.dados; metodo = 0; }
      const lh = new DataView(new ArrayBuffer(30));
      lh.setUint32(0, 0x04034b50, true); lh.setUint16(4, 20, true); lh.setUint16(6, 0x0800, true); lh.setUint16(8, metodo, true); lh.setUint16(10, 0, true); lh.setUint16(12, 0x21, true);
      lh.setUint32(14, crc, true); lh.setUint32(18, comp.length, true); lh.setUint32(22, a.dados.length, true); lh.setUint16(26, nome.length, true); lh.setUint16(28, 0, true);
      partes.push(new Uint8Array(lh.buffer), nome, comp);
      const ch = new DataView(new ArrayBuffer(46));
      ch.setUint32(0, 0x02014b50, true); ch.setUint16(4, 20, true); ch.setUint16(6, 20, true); ch.setUint16(8, 0x0800, true); ch.setUint16(10, metodo, true); ch.setUint16(12, 0, true); ch.setUint16(14, 0x21, true);
      ch.setUint32(16, crc, true); ch.setUint32(20, comp.length, true); ch.setUint32(24, a.dados.length, true); ch.setUint16(28, nome.length, true);
      ch.setUint32(42, off, true);
      central.push(new Uint8Array(ch.buffer), nome);
      off += 30 + nome.length + comp.length;
    }
    const tam = central.reduce((s, x) => s + x.length, 0), fim = new DataView(new ArrayBuffer(22));
    fim.setUint32(0, 0x06054b50, true); fim.setUint16(8, arquivos.length, true); fim.setUint16(10, arquivos.length, true); fim.setUint32(12, tam, true); fim.setUint32(16, off, true);
    return new Blob([...partes, ...central, new Uint8Array(fim.buffer)], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' });
  }

  const colRef = n => { let s = ''; n++; while (n > 0) { const m = (n - 1) % 26; s = String.fromCharCode(65 + m) + s; n = Math.floor((n - 1) / 26); } return s; };
  const xmlEsc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  const limpa = s => String(s).replace(/[\u0000-\u0008\u000B\u000C\u000E-\u001F\uFFFE\uFFFF]/g, '');
  /* número em pt-BR ("1.234,50", "R$ 10,00") ou simples ("12.5") -> Number; senão null */
  function numBR(v) {
    if (typeof v === 'number') return isFinite(v) ? v : null;
    const t = String(v ?? '').trim().replace(/^R\$\s*/, '');
    if (!t) return null;
    if (/^-?\d{1,3}(\.\d{3})+(,\d+)?$/.test(t)) return Number(t.replace(/\./g, '').replace(',', '.'));
    if (/^-?\d+(,\d+)?$/.test(t)) return Number(t.replace(',', '.'));
    if (/^-?\d+\.\d+$/.test(t)) return Number(t);
    return null;
  }
  function dataSerial(v) {
    const t = String(v ?? '').trim(); let d, m, y, x;
    if ((x = t.match(/^(\d{1,2})\/(\d{1,2})\/(\d{4})/))) { d = +x[1]; m = +x[2]; y = +x[3]; }
    else if ((x = t.match(/^(\d{4})-(\d{2})-(\d{2})/))) { y = +x[1]; m = +x[2]; d = +x[3]; }
    else return null;
    if (m < 1 || m > 12 || d < 1 || d > 31) return null;
    return Math.round((Date.UTC(y, m - 1, d) - Date.UTC(1899, 11, 30)) / 86400000);
  }
  const ESTILO = { numero: 2, decimal: 3, moeda: 4, data: 5 };
  const STYLES = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">'
    + '<numFmts count="2"><numFmt numFmtId="164" formatCode="&quot;R$&quot;\\ #,##0.00"/><numFmt numFmtId="165" formatCode="dd/mm/yyyy"/></numFmts>'
    + '<fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts>'
    + '<fills count="3"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FFE8EEF9"/><bgColor indexed="64"/></patternFill></fill></fills>'
    + '<borders count="2"><border><left/><right/><top/><bottom/><diagonal/></border><border><left/><right/><top/><bottom style="thin"><color rgb="FF9AA7BD"/></bottom><diagonal/></border></borders>'
    + '<cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>'
    + '<cellXfs count="6"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>'
    + '<xf numFmtId="0" fontId="1" fillId="2" borderId="1" xfId="0" applyFont="1" applyFill="1" applyBorder="1"><alignment vertical="center"/></xf>'
    + '<xf numFmtId="3" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/><xf numFmtId="4" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>'
    + '<xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/><xf numFmtId="165" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/></cellXfs>'
    + '<cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles></styleSheet>';

  /* planilha = { nome, cols: [{ nome, fmt, k }], linhas: [[...]] }  ->  XML da planilha */
  function xmlPlanilha(p, primeira) {
    const nC = p.cols.length, nL = Math.min(p.linhas.length, MAX_LIN_XLSX);
    const larg = p.cols.map(c => Math.min(60, Math.max(8, String(c.nome).length + 3)));
    const amostra = Math.min(nL, 300);
    for (let r = 0; r < amostra; r++) p.cols.forEach((c, j) => { const v = p.linhas[r][c.k]; if (v != null) { const l = String(v).length + 2; if (l > larg[j]) larg[j] = Math.min(60, l); } });
    const out = ['<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">',
      `<sheetViews><sheetView workbookViewId="0"${primeira ? ' tabSelected="1"' : ''}><pane ySplit="1" topLeftCell="A2" activePane="bottomLeft" state="frozen"/></sheetView></sheetViews><sheetFormatPr defaultRowHeight="15"/>`,
      `<cols>${larg.map((w, j) => `<col min="${j + 1}" max="${j + 1}" width="${w}" customWidth="1"/>`).join('')}</cols><sheetData>`];
    out.push(`<row r="1">${p.cols.map((c, j) => `<c r="${colRef(j)}1" s="1" t="inlineStr"><is><t xml:space="preserve">${xmlEsc(limpa(c.nome))}</t></is></c>`).join('')}</row>`);
    let bloco = [];
    for (let r = 0; r < nL; r++) {
      const lin = p.linhas[r], n = r + 2; let h = `<row r="${n}">`;
      for (let j = 0; j < nC; j++) {
        const c = p.cols[j], v = lin[c.k]; if (v == null || v === '') continue;
        const ref = colRef(j) + n, st = ESTILO[c.fmt];
        if (typeof v === 'number') { if (isFinite(v)) h += `<c r="${ref}"${st ? ` s="${st}"` : ''}><v>${v}</v></c>`; continue; }
        if (st) {
          const x = c.fmt === 'data' ? dataSerial(v) : numBR(v);
          if (x != null) { h += `<c r="${ref}" s="${st}"><v>${x}</v></c>`; continue; }
        }
        h += `<c r="${ref}" t="inlineStr"><is><t xml:space="preserve">${xmlEsc(limpa(v))}</t></is></c>`;
      }
      bloco.push(h + '</row>');
      if (bloco.length >= 2000) { out.push(bloco.join('')); bloco = []; }
    }
    out.push(bloco.join(''), '</sheetData>');
    if (nC) out.push(`<autoFilter ref="A1:${colRef(nC - 1)}${nL + 1}"/>`);
    out.push('</worksheet>');
    return out.join('');
  }
  const nomePlanilha = (base, usados) => {
    let n = String(base || 'Planilha').replace(/[\\/*?:\[\]]/g, '-').replace(/^'+|'+$/g, '').trim().slice(0, 31) || 'Planilha', k = 2, t = n;
    while (usados.has(t.toLowerCase())) { const suf = ` (${k++})`; t = n.slice(0, 31 - suf.length) + suf; }
    usados.add(t.toLowerCase()); return t;
  };
  async function montarXlsx(planilhas) {
    const enc = new TextEncoder(), usados = new Set(), nomes = planilhas.map(p => nomePlanilha(p.nome, usados));
    const arq = [
      { nome: '[Content_Types].xml', texto: '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>'
        + planilhas.map((_, i) => `<Override PartName="/xl/worksheets/sheet${i + 1}.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>`).join('') + '</Types>' },
      { nome: '_rels/.rels', texto: '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>' },
      { nome: 'xl/workbook.xml', texto: '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><bookViews><workbookView/></bookViews><sheets>'
        + nomes.map((n, i) => `<sheet name="${xmlEsc(n)}" sheetId="${i + 1}" r:id="rId${i + 1}"/>`).join('') + '</sheets></workbook>' },
      { nome: 'xl/_rels/workbook.xml.rels', texto: '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
        + planilhas.map((_, i) => `<Relationship Id="rId${i + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet${i + 1}.xml"/>`).join('')
        + `<Relationship Id="rId${planilhas.length + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>` },
      { nome: 'xl/styles.xml', texto: STYLES },
    ];
    planilhas.forEach((p, i) => arq.push({ nome: `xl/worksheets/sheet${i + 1}.xml`, texto: xmlPlanilha(p, i === 0) }));
    return zip(arq.map(a => ({ nome: a.nome, dados: enc.encode(a.texto) })));
  }
  function baixar(blob, nomeArq) {
    const u = URL.createObjectURL(blob), a = document.createElement('a');
    a.href = u; a.download = nomeArq; document.body.appendChild(a); a.click(); a.remove(); setTimeout(() => URL.revokeObjectURL(u), 4000);
  }
  const stamp = () => { const d = new Date(), p = n => String(n).padStart(2, '0'); return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`; };

  /* ---- janela "Exportar abas para Excel" */
  let EXP = null;
  const janelaExportar = () => {
    if (S.busy) return toast('Aguarde o término da operação em andamento.', 'err');
    if (!EXP || !EXP.ed) EXP = { title: 'Exportar abas para Excel', ed: { nome: 'DataAnalyzer_' + stamp() } };
    S.abas.forEach((a, i) => { if (EXP.ed['s' + a.uid] === undefined) EXP.ed['s' + a.uid] = true; });
    EXP.body = () => {
      const ed = EXP.ed;
      return `<p class="hint">Cada aba selecionada vira uma <b>planilha</b> do mesmo arquivo .xlsx. Vale o que aparece na grade: colunas removidas/ocultas e linhas removidas ficam de fora, e os nomes novos e formatos (número, moeda, data) são mantidos.</p>`
        + `<div class="cb-lista">${S.abas.map((a, i) => { const e = estado(i), pode = !!(e.preview || (e.atual.origem && e.atual.origem.conexaoId));
          return `<label class="cb-it ${pode ? '' : 'off'}"><input type="checkbox" data-m="s${a.uid}" ${ed['s' + a.uid] && pode ? 'checked' : ''} ${pode ? '' : 'disabled'}><span class="t">${esc(abaNome(e))}${i === S.ai ? ' <small>(aba atual)</small>' : ''}${e.atual.derivado ? ' <small>(mesclagem)</small>' : ''}</span><small>${pode ? (e.preview ? n0((e.preview.completo || e.preview).corrigido.length) + ' linhas na prévia' : 'sem prévia — será lida ao exportar') : 'sem origem escolhida'}</small></label>`; }).join('')}</div>`
        + `<label class="lbl">Nome do arquivo</label><input type="text" data-m="nome" value="${esc(ed.nome)}" maxlength="120" autocomplete="off">`;
    };
    EXP.footer = () => `<span class="sp"></span><button class="btn" data-act="mclose">Cancelar</button><button class="btn pri" data-act="cbexpgo">${ic('download', 15)} Exportar</button>`;
    openModal(EXP);
  };
  async function exportar() {
    const ed = EXP && EXP.ed; if (!ed) return;
    const sel = S.abas.map((a, i) => ({ a, i })).filter(x => ed['s' + x.a.uid] !== false && (estado(x.i).preview || (estado(x.i).atual.origem && estado(x.i).atual.origem.conexaoId)));
    if (!sel.length) return toast('Marque ao menos uma aba.', 'err');
    const arquivo = (String(ed.nome || '').trim().replace(/[\\/:*?"<>|]+/g, '_') || 'DataAnalyzer_' + stamp()).replace(/\.xlsx$/i, '') + '.xlsx';
    closeModal(); toast('Gerando o Excel… (lendo as abas)');
    const planilhas = [], avisos = []; let total = 0;
    try {
      for (const { i } of sel) {
        const d = await lerAba(i); if (!d) continue;
        if (d.parcial) avisos.push(`“${d.nome}”: usei só as linhas da prévia`);
        const grupos = new Map(); d.cols.forEach(c => { const k = c.aba || ''; if (!grupos.has(k)) grupos.set(k, []); grupos.get(k).push(c); });
        if (!grupos.has('')) grupos.set('', []);
        [...grupos.entries()].sort((a, b) => (a[0] === '') ? -1 : (b[0] === '') ? 1 : 0).forEach(([ab, cols]) => {
          if (ab !== '' && !cols.length) return;
          if (d.linhas.length > MAX_LIN_XLSX) avisos.push(`“${d.nome}”: o Excel aceita ${n0(MAX_LIN_XLSX)} linhas; as demais ficaram de fora`);
          planilhas.push({ nome: ab ? `${d.nome} - ${ab}` : d.nome, cols, linhas: d.linhas }); total += Math.min(d.linhas.length, MAX_LIN_XLSX);
        });
      }
      if (!planilhas.length) return toast('Nenhuma aba tinha dados para exportar. Atualize os dados (F5).', 'err');
      baixar(await montarXlsx(planilhas), arquivo);
      toast(`Excel gerado: ${planilhas.length} planilha(s), ${n0(total)} linha(s).${avisos.length ? ' Atenção: ' + avisos.join('; ') + '.' : ''}`, avisos.length ? '' : 'ok');
    } catch (e) { toast('Não foi possível gerar o Excel: ' + (e && e.message || e), 'err'); }
  }

  /* ================================================================== 1) MESCLAR CONSULTAS */
  const TIPOS = {
    inner: ['Interna', 'Só as linhas que existem nas duas tabelas'],
    left: ['Externa esquerda', 'Todas da esquerda + as que casarem da direita'],
    right: ['Externa direita', 'Todas da direita + as que casarem da esquerda'],
    full: ['Externa completa', 'Todas as linhas das duas tabelas'],
    antiL: ['Anti esquerda', 'Só as da esquerda que NÃO existem na direita'],
    antiR: ['Anti direita', 'Só as da direita que NÃO existem na esquerda'],
  };
  let MESC = null;
  function janelaMesclar() {
    if (S.busy) return toast('Aguarde o término da operação em andamento.', 'err');
    if (!S.preview) return toast('Atualize os dados desta aba (F5) antes de mesclar.', 'err');
    const outras = S.abas.map((a, i) => i).filter(i => i !== S.ai && estado(i).preview);
    if (!outras.length) return toast('Abra o segundo arquivo em outra aba (botão +), escolha a origem e atualize os dados. Depois volte aqui.', 'err');
    const esq = colunasVisiveis(estado(S.ai));
    if (!esq.length) return toast('Esta aba não tem colunas visíveis.', 'err');
    MESC = { title: 'Mesclar consultas', ed: { dir: String(outras[0]), tipo: 'left', np: 1, norm: true, nome: '', _dirAnt: null }, outras };
    MESC.body = () => corpoMesclar(); MESC.footer = () => `<span class="sp"></span><button class="btn" data-act="mclose">Cancelar</button><button class="btn pri" data-act="cbmesgo">${ic('merge', 15)} Mesclar</button>`;
    openModal(MESC);
  }
  function corpoMesclar() {
    const ed = MESC.ed, ie = S.ai, id = +ed.dir, E = estado(ie), D = estado(id), ce = colunasVisiveis(E), cd = colunasVisiveis(D);
    const opt = (cols, sel) => cols.map(c => `<option value="${esc(c.id)}" ${c.id === sel ? 'selected' : ''}>${esc(c.nome)}</option>`).join('');
    if (ed._dirAnt !== ed.dir) {                                   // trocou a tabela da direita: recalcula chaves sugeridas
      Object.keys(ed).filter(k => /^[ed]\d+$|^t:/.test(k)).forEach(k => delete ed[k]);
      const igual = ce.find(c => cd.some(d => semAcento(d.nome).toLowerCase() === semAcento(c.nome).toLowerCase()));
      ed.e0 = (igual || ce[0]).id; ed.d0 = (cd.find(d => igual && semAcento(d.nome).toLowerCase() === semAcento(igual.nome).toLowerCase()) || cd[0] || {}).id; ed.np = 1; ed._dirAnt = ed.dir;
      ed.nome = `${abaNome(E)} + ${abaNome(D)}`;
    }
    const pares = Array.from({ length: ed.np }, (_, p) => `<div class="cb-par"><select data-m="e${p}">${opt(ce, ed['e' + p])}</select><span class="eq">=</span><select data-m="d${p}">${opt(cd, ed['d' + p])}</select>`
      + `${ed.np > 1 ? `<button class="ibtn" type="button" data-act="cbpdel" data-i="${p}" title="Remover esta chave">${ic('x', 14)}</button>` : ''}</div>`).join('');
    const chaves = new Set(Array.from({ length: ed.np }, (_, p) => ed['d' + p]));
    const traz = cd.map(c => `<label class="cb-it"><input type="checkbox" data-m="t:${esc(c.id)}" ${(ed['t:' + c.id] ?? !chaves.has(c.id)) ? 'checked' : ''}><span class="t">${esc(c.nome)}</span></label>`).join('');
    return `<p class="hint">Como o <b>Mesclar consultas</b> do Power Query: liga as linhas das duas abas pelas colunas-chave. O resultado abre numa <b>aba nova</b>.</p>`
      + `<div class="cb-duas"><div><label class="lbl">Tabela da esquerda (esta aba)</label><div class="cb-fixo">${esc(abaNome(E))} <small>${n0((E.preview.completo || E.preview).corrigido.length)} linhas na prévia</small></div></div>`
      + `<div><label class="lbl">Tabela da direita</label><select data-m="dir" data-rr="1">${MESC.outras.map(i => `<option value="${i}" ${String(i) === String(ed.dir) ? 'selected' : ''}>${esc(abaNome(estado(i)))}</option>`).join('')}</select></div></div>`
      + `<label class="lbl">Tipo de junção</label><select data-m="tipo" data-rr="1">${Object.entries(TIPOS).map(([k, v]) => `<option value="${k}" ${ed.tipo === k ? 'selected' : ''}>${v[0]} — ${v[1]}</option>`).join('')}</select>`
      + `<label class="lbl">Colunas de ligação (esquerda = direita)</label>${pares}<button class="btn sm" type="button" data-act="cbpadd">${ic('plus', 14)} Adicionar outra chave</button>`
      + `<label class="chk"><input type="checkbox" data-m="norm" ${ed.norm ? 'checked' : ''}> Ignorar maiúsculas, acentos e espaços nas pontas ao comparar</label>`
      + (ed.tipo === 'antiL' ? '<p class="hint">Anti esquerda: o resultado só tem as colunas da esquerda.</p>' : `<label class="lbl">Colunas da direita que entram no resultado</label><div class="cb-lista cb-grade">${traz}</div>`)
      + `<label class="lbl">Nome da nova aba</label><input type="text" data-m="nome" value="${esc(ed.nome)}" maxlength="120" autocomplete="off">`;
  }
  async function mesclar() {
    const ed = MESC && MESC.ed; if (!ed) return;
    const ie = S.ai, id = +ed.dir, tipo = ed.tipo, np = ed.np;
    const pares = Array.from({ length: np }, (_, p) => [ed['e' + p], ed['d' + p]]);
    if (pares.some(([a, b]) => !a || !b)) return toast('Escolha as colunas de ligação.', 'err');
    const nome = String(ed.nome || '').trim() || 'Mesclagem', normal = !!ed.norm;
    const chavesD = new Set(pares.map(([, b]) => b)), inclui = c => (ed['t:' + c.id] ?? !chavesD.has(c.id));
    closeModal(); toast('Lendo as duas tabelas…');
    try {
      const [L, R] = [await lerAba(ie), await lerAba(id)];
      if (!L || !R) return toast('Não consegui ler uma das abas.', 'err');
      const il = pares.map(([a]) => L.cols.find(c => c.id === a)), ir = pares.map(([, b]) => R.cols.find(c => c.id === b));
      if (il.some(c => !c) || ir.some(c => !c)) return toast('Uma coluna de ligação não está mais visível.', 'err');
      const colsD = tipo === 'antiR' ? R.cols : R.cols.filter(inclui);
      const colsE = tipo === 'antiR' ? [] : L.cols;
      const colsDF = tipo === 'antiL' ? [] : colsD;
      /* nomes do resultado: repetido recebe o nome da aba da direita */
      const vistos = new Set(), unico = (base, suf) => { let n = base, k = 2; if (vistos.has(n.toLowerCase())) n = `${base} (${suf})`; while (vistos.has(n.toLowerCase())) n = `${base} (${suf} ${k++})`; vistos.add(n.toLowerCase()); return n; };
      const nomesE = colsE.map(c => unico(c.nome, L.nome)), nomesD = colsDF.map(c => unico(c.nome, R.nome));
      const chave = (lin, cols) => { const p = []; for (const c of cols) { let v = lin[c.k]; v = v == null ? '' : String(v); if (normal) v = semAcento(v).trim().toLowerCase(); if (v === '') return null; p.push(v); } return p.join(SEP); };
      const mapa = new Map();
      R.linhas.forEach((lin, k) => { const kk = chave(lin, ir); if (kk == null) return; let a = mapa.get(kk); if (!a) mapa.set(kk, a = []); a.push(k); });
      const usadoD = new Uint8Array(R.linhas.length), saida = [], vazioD = colsDF.map(() => null), vazioE = colsE.map(() => null);
      const cE = lin => colsE.map(c => lin[c.k]), cD = lin => colsDF.map(c => lin[c.k]);
      let casou = 0, soE = 0, soD = 0;
      for (const lin of L.linhas) {
        const kk = chave(lin, il), alvo = kk == null ? null : mapa.get(kk);
        if (alvo) { casou++; alvo.forEach(k => { usadoD[k] = 1; if (tipo !== 'antiL' && tipo !== 'antiR') saida.push([...cE(lin), ...cD(R.linhas[k])]); }); }
        else { soE++; if (tipo === 'left' || tipo === 'full' || tipo === 'antiL') saida.push([...cE(lin), ...vazioD]); }
      }
      if (tipo === 'right' || tipo === 'full' || tipo === 'antiR') {
        R.linhas.forEach((lin, k) => {
          if (usadoD[k]) return; soD++;
          const e = vazioE.slice();
          if (tipo !== 'antiR') ir.forEach((c, p) => { const j = colsE.indexOf(il[p]); if (j >= 0) e[j] = lin[c.k]; });      // a chave da esquerda recebe o valor da direita
          saida.push([...e, ...cD(lin)]);
        });
      } else R.linhas.forEach((_, k) => { if (!usadoD[k]) soD++; });
      const colunas = [...nomesE, ...nomesD];
      if (!colunas.length) return toast('O resultado ficou sem colunas.', 'err');
      const pv = { colunas, original: saida, corrigido: saida, lidas: saida.length, removidas: 0, alteracoes: 0, avisos: [], indices: null, carga: 'ok' };
      pv.completo = pv;
      const proc = { ...novoProc(), nome, derivado: { tipo, esquerda: L.nome, direita: R.nome, chaves: pares.map(([a, b], p) => `${il[p].nome} = ${ir[p].nome}`) } };
      proc.origem = { conexaoId: '', objeto: '' };
      abaNova({ ...vazioAba(), atual: proc, preview: pv, colunas, tab: 'previa', dirty: false });
      toast(`Mesclagem pronta: ${n0(saida.length)} linha(s) — ${n0(casou)} da esquerda casaram; ${n0(soE)} só na esquerda; ${n0(soD)} só na direita.${L.parcial || R.parcial ? ' Atenção: usei só as linhas da prévia em uma das abas.' : ''}`, 'ok');
    } catch (e) { toast('Não foi possível mesclar: ' + (e && e.message || e), 'err'); }
  }

  /* ------------------------------------------------------------------ ações e faixa de opções */
  Object.assign(A, {
    cbmesclar: janelaMesclar, cbmesgo: mesclar, cbexportar: janelaExportar, cbexpgo: exportar,
    cbpadd: () => { if (!MESC) return; const ed = MESC.ed, ce = colunasVisiveis(estado(S.ai)), cd = colunasVisiveis(estado(+ed.dir)); ed['e' + ed.np] = (ce[0] || {}).id; ed['d' + ed.np] = (cd[0] || {}).id; ed.np++; openModal(MESC); },
    cbpdel: b => { if (!MESC) return; const ed = MESC.ed, i = +b.dataset.i; for (let p = i; p < ed.np - 1; p++) { ed['e' + p] = ed['e' + (p + 1)]; ed['d' + p] = ed['d' + (p + 1)]; } delete ed['e' + (ed.np - 1)]; delete ed['d' + (ed.np - 1)]; ed.np--; openModal(MESC); },
  });
  const ribbon = () => rbG('Combinar', rbB('cbmesclar', 'merge', 'Mesclar consultas…', { big: 1, dis: !!S.busy || !S.preview, tip: 'Junta esta aba com outra aba aberta por colunas-chave (como o Power Query). O resultado abre numa aba nova' }),
    rbB('cbexportar', 'xlsx', 'Exportar abas…', { big: 1, dis: !!S.busy, tip: 'Grava todas as abas abertas num único Excel, uma planilha por aba' }));
  return { ribbon, exportar: janelaExportar, mesclar: janelaMesclar, lerAba, montarXlsx };
};
