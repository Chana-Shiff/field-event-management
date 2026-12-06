// WARNING: do not run this on the current documents. Since 6.12.2026 docs/architecture.docx is the submitted
// document and is edited directly in Word, including diagrams that were fixed there by hand. Running this
// script would overwrite those edits. Kept for reference only.
//
// Builds docs/architecture.docx from docs/architecture.md (right-to-left, Mermaid as PNG).
// Needs: npm packages docx and marked. Diagrams first: each ```mermaid block k saved as <dia>/dk.mmd and rendered with
// mermaid-cli to <dia>/dk.png. The build fails if a .mmd differs from the block at that position.
// Usage: node scripts/build-docx.js docs/architecture.md docs/architecture.docx <dia>
// Markdown -> DOCX, right-to-left, with Mermaid diagrams as PNG.
const fs = require('fs');
const path = require('path');
const { marked } = require('marked');
const sizeOf = (f) => { const b = fs.readFileSync(f); return { w: b.readUInt32BE(16), h: b.readUInt32BE(20) }; };
const D = require('docx');
const { Document, Packer, Paragraph, TextRun, Table, TableRow, TableCell, WidthType, ShadingType,
  BorderStyle, ImageRun, HeadingLevel, AlignmentType, LevelFormat, Footer, PageNumber, TableLayoutType } = D;

const SRC = process.argv[2], OUT = process.argv[3], DIA = process.argv[4];
const FONT = 'Arial', MONO = 'Consolas';
const PAGE_W = 11906, MARGIN = 1134, CONTENT_W = PAGE_W - 2 * MARGIN; // A4, 2 cm margins
const BODY = 21; // 10.5pt half-points
const TBL = 19;

// --- bidi: split text into Hebrew (rtl) and Latin (ltr) runs ---------------
const isH = (c) => /[֐-׿]/.test(c);
const isL = (c) => /[A-Za-z0-9À-ɏ]/.test(c);
const isSep = (c) => c === '\u00B7' || c === '\u2190'; // list separator: always follows the paragraph (RTL)
function bidiSplit(text) {
  const cls = [...text].map((c) => (isH(c) ? 'H' : isL(c) ? 'L' : 'N'));
  const chars = [...text];
  // bracket pairs: Hebrew inside or before -> RTL; Latin inside after Latin -> LTR (like UBA rule N0)
  const OPEN = '([{', CLOSE = ')]}', stack = [];
  for (let i = 0; i < chars.length; i++) {
    const o = OPEN.indexOf(chars[i]), c = CLOSE.indexOf(chars[i]);
    if (o >= 0) stack.push([i, o]);
    else if (c >= 0) {
      let k = stack.length - 1; while (k >= 0 && stack[k][1] !== c) k--;
      if (k < 0) continue;
      const [oi] = stack[k]; stack.length = k;
      const inner = cls.slice(oi + 1, i);
      let prev = null; for (let p = oi - 1; p >= 0; p--) if (cls[p] === 'H' || cls[p] === 'L') { prev = cls[p]; break; }
      let next = null; for (let p = i + 1; p < cls.length; p++) if (cls[p] === 'H' || cls[p] === 'L') { next = cls[p]; break; }
      const v = inner.includes('H') ? 'H' : inner.includes('L') && (prev === 'L' || (prev === null && next === 'L')) ? 'L' : 'H';
      cls[oi] = cls[i] = v;
    }
  }
  // neutrals between two L's become L; all other neutrals follow the paragraph (H)
  for (let i = 0; i < cls.length; i++) {
    if (cls[i] !== 'N') continue;
    let j = i; while (j < cls.length && cls[j] === 'N') j++;
    const prev = i > 0 ? cls[i - 1] : null, next = j < cls.length ? cls[j] : null;
    const v = prev === 'L' && next === 'L' && !chars.slice(i, j).some(isSep) ? 'L' : 'H';
    for (let k = i; k < j; k++) cls[k] = v;
    // a dot or slash glued to the start of a Latin word (".NET") belongs to it
    if (next === 'L' && v === 'H') for (let k = j - 1; k >= i && /[.#@$\/~_]/.test(chars[k]); k--) cls[k] = 'L';
    i = j - 1;
  }
  const out = [];
  for (let i = 0; i < chars.length; i++) {
    if (out.length && out[out.length - 1].c === cls[i]) out[out.length - 1].t += chars[i];
    else out.push({ c: cls[i], t: chars[i] });
  }
  return out;
}
function textRuns(text, st) {
  text = text.replace(/&quot;/g, '"').replace(/&#39;/g, "'").replace(/&amp;/g, '&').replace(/&lt;/g, '<').replace(/&gt;/g, '>');
  const fix = (s) => s.c !== 'L' ? s.t : (isL(s.t[0]) ? '' : '\u200E') + s.t + (isL(s.t[s.t.length - 1]) ? '' : '\u200E');
  return bidiSplit(text).map((s) => new TextRun({
    text: fix(s), rightToLeft: s.c === 'H', font: FONT, bold: st.bold, boldComplexScript: st.bold,
    italics: st.italic, italicsComplexScript: st.italic, size: st.size, sizeComplexScript: st.size, color: st.color,
  }));
}
function codeRun(text, st) {
  text = text.replace(/&quot;/g, '"').replace(/&#39;/g, "'").replace(/&amp;/g, '&').replace(/&lt;/g, '<').replace(/&gt;/g, '>');
  const ltr = !isH(text[0] || '');
  if (ltr) text = '\u200E' + text + '\u200E';
  return new TextRun({ text, font: { ascii: MONO, hAnsi: MONO, cs: FONT }, size: st.size - 1, sizeComplexScript: st.size - 1,
    bold: st.bold, color: '8B1A1A', rightToLeft: !ltr });
}
function inline(tokens, st) {
  const runs = [];
  for (const t of tokens || []) {
    switch (t.type) {
      case 'strong': runs.push(...inline(t.tokens, { ...st, bold: true })); break;
      case 'em': runs.push(...inline(t.tokens, { ...st, italic: true })); break;
      case 'codespan': runs.push(codeRun(t.text, st)); break;
      case 'link': runs.push(...inline(t.tokens, st)); break;
      case 'br': runs.push(new TextRun({ break: 1 })); break;
      case 'html': if (/^<br\s*\/?>$/i.test(t.text.trim())) { runs.push(new TextRun({ break: 1 })); break; }
      // falls through
      case 'text': case 'escape':
        if (t.tokens) runs.push(...inline(t.tokens, st)); else runs.push(...textRuns(t.text, st)); break;
      default: if (t.text) runs.push(...textRuns(t.text, st));
    }
  }
  return runs;
}
const para = (children, opts = {}) => new Paragraph({ bidirectional: true, children, spacing: { after: 100, line: 276 }, ...opts });

// --- tables ------------------------------------------------------------------
const border = { style: BorderStyle.SINGLE, size: 4, color: 'BFBFBF' };
const borders = { top: border, bottom: border, left: border, right: border };
function plain(tokens) { return (tokens || []).map((t) => t.tokens ? plain(t.tokens) : (t.text || '')).join(''); }
function table(t) {
  const n = t.header.length;
  const len = Array(n).fill(4);
  for (const row of [t.header, ...t.rows]) row.forEach((c, i) => { len[i] = Math.max(len[i], Math.min(plain(c.tokens).length, 160)); });
  const tot = len.reduce((a, b) => a + Math.sqrt(b), 0);
  let widths = len.map((l) => Math.max(900, Math.round(CONTENT_W * Math.sqrt(l) / tot)));
  const scale = CONTENT_W / widths.reduce((a, b) => a + b, 0);
  widths = widths.map((w) => Math.floor(w * scale));
  widths[0] += CONTENT_W - widths.reduce((a, b) => a + b, 0);
  const mk = (cell, i, head) => new TableCell({
    width: { size: widths[i], type: WidthType.DXA }, borders,
    shading: head ? { fill: 'DCE6F2', type: ShadingType.CLEAR, color: 'auto' } : undefined,
    margins: { top: 60, bottom: 60, left: 100, right: 100 },
    children: [new Paragraph({ bidirectional: true, spacing: { after: 0 }, children: inline(cell.tokens, { size: TBL, bold: head }) })],
  });
  return new Table({
    width: { size: CONTENT_W, type: WidthType.DXA }, columnWidths: widths, visuallyRightToLeft: true, layout: TableLayoutType.FIXED,
    rows: [new TableRow({ tableHeader: true, children: t.header.map((c, i) => mk(c, i, true)) }),
      ...t.rows.map((r) => new TableRow({ cantSplit: true, children: r.map((c, i) => mk(c, i, false)) }))],
  });
}

// --- blocks ------------------------------------------------------------------
let dia = 0;
const out = [];
const HL = { 1: HeadingLevel.TITLE, 2: HeadingLevel.HEADING_1, 3: HeadingLevel.HEADING_2, 4: HeadingLevel.HEADING_3 };
function list(t, level, numRef) {
  t.items.forEach((it) => {
    for (const b of it.tokens) {
      if (b.type === 'list') { list(b, level + 1, b.ordered ? 'num' + (++numInst) : 'bul'); continue; }
      out.push(new Paragraph({ bidirectional: true, numbering: { reference: numRef, level }, spacing: { after: 60, line: 276 },
        children: inline(b.tokens || [{ type: 'text', text: b.text }], { size: BODY }) }));
    }
  });
}
let numInst = 0;
const ordered = [];
for (const t of marked.lexer(fs.readFileSync(SRC, 'utf8'))) {
  switch (t.type) {
    case 'heading':
      out.push(new Paragraph({ heading: HL[t.depth], bidirectional: true, children: inline(t.tokens, {}) }));
      break;
    case 'paragraph': out.push(para(inline(t.tokens, { size: BODY }))); break;
    case 'blockquote':
      for (const b of t.tokens) out.push(para(inline(b.tokens, { size: BODY, italic: false, color: '404040' }), {
        shading: { fill: 'F2F2F2', type: ShadingType.CLEAR, color: 'auto' },
        border: { right: { style: BorderStyle.SINGLE, size: 18, color: '4F81BD', space: 6 } } }));
      break;
    case 'list': {
      const ref = t.ordered ? 'num' + (++numInst) : 'bul';
      if (t.ordered) ordered.push(ref);
      list(t, 0, ref);
      break;
    }
    case 'table': out.push(table(t)); out.push(para([], { spacing: { after: 60 } })); break;
    case 'code':
      if (t.lang === 'mermaid') {
        const src = path.join(DIA, `d${dia}.mmd`);
        if (!fs.existsSync(src) || fs.readFileSync(src, 'utf8').trim() !== t.text.trim())
          throw new Error(`diagram ${dia} is stale: render ${src} again from the document`);
        const f = path.join(DIA, `d${dia++}.png`);
        const { w, h } = sizeOf(f);
        const maxW = 540, maxH = 360;
        const s = Math.min(maxW / (w / 2), maxH / (h / 2), 1);
        out.push(new Paragraph({ alignment: AlignmentType.CENTER, spacing: { before: 120, after: 160 },
          children: [new ImageRun({ type: 'png', data: fs.readFileSync(f), transformation: { width: Math.round(w / 2 * s), height: Math.round(h / 2 * s) } })] }));
      } else {
        for (const line of t.text.split('\n')) out.push(new Paragraph({ bidirectional: false, spacing: { after: 0, line: 240 },
          shading: { fill: 'F5F5F5', type: ShadingType.CLEAR, color: 'auto' },
          children: [new TextRun({ text: line || ' ', font: MONO, size: 17 })] }));
        out.push(para([], { spacing: { after: 60 } }));
      }
      break;
    case 'hr': out.push(new Paragraph({ border: { bottom: { style: BorderStyle.SINGLE, size: 6, color: 'BFBFBF', space: 1 } }, spacing: { after: 120 } })); break;
    case 'space': break;
    default: if (t.text) out.push(para(textRuns(t.text, { size: BODY })));
  }
}
if (dia !== fs.readdirSync(DIA).filter((f) => f.endsWith('.png')).length) throw new Error('diagram count mismatch ' + dia);

const hd = (size, color, before, after) => ({ run: { font: FONT, size, sizeComplexScript: size, bold: true, boldComplexScript: true, color, rightToLeft: true },
  paragraph: { spacing: { before, after }, keepNext: true, keepLines: true, bidirectional: true } });
const lvl = (format, text, i) => ({ level: i, format, text, alignment: AlignmentType.START,
  style: { paragraph: { indent: { start: 360 + 360 * i, hanging: 300 } } } });
const doc = new Document({
  creator: 'Field Event Management System', title: 'Field Event Management System – מסמך ארכיטקטורה',
  styles: {
    default: { document: { run: { font: FONT, size: BODY, sizeComplexScript: BODY } } },
    paragraphStyles: [
      { id: 'Title', name: 'Title', basedOn: 'Normal', next: 'Normal', ...hd(40, '1F3864', 0, 240) },
      { id: 'Heading1', name: 'Heading 1', basedOn: 'Normal', next: 'Normal', quickFormat: true, ...hd(30, '1F3864', 360, 140) },
      { id: 'Heading2', name: 'Heading 2', basedOn: 'Normal', next: 'Normal', quickFormat: true, ...hd(25, '2E5395', 240, 100) },
      { id: 'Heading3', name: 'Heading 3', basedOn: 'Normal', next: 'Normal', quickFormat: true, ...hd(22, '2E5395', 200, 80) },
    ],
  },
  numbering: { config: [
    { reference: 'bul', levels: [0, 1, 2].map((i) => lvl(LevelFormat.BULLET, ['•', '◦', '▪'][i], i)) },
    ...Array.from({ length: numInst }, (_, k) => ({ reference: 'num' + (k + 1), levels: [0, 1, 2].map((i) => lvl(LevelFormat.DECIMAL, `%${i + 1}.`, i)) })),
  ] },
  sections: [{
    properties: { page: { size: { width: PAGE_W, height: 16838 }, margin: { top: MARGIN, bottom: MARGIN, left: MARGIN, right: MARGIN } } },
    footers: { default: new Footer({ children: [new Paragraph({ alignment: AlignmentType.CENTER,
      children: [new TextRun({ children: [PageNumber.CURRENT], size: 18 })] })] }) },
    children: out,
  }],
});
Packer.toBuffer(doc).then((b) => { fs.writeFileSync(OUT, b); console.log('ok', out.length, 'blocks,', dia, 'diagrams'); });
