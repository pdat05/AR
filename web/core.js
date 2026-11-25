// Luật ghép phân tử — bản JavaScript của Assets/_Project/Scripts/Core (giữ đúng mục 8.2, 8.3 của kế hoạch).
export const ELEMENTS = {
  H:  { sym: 'H',  name: 'Hydrogen',   color: '#FFFFFF', r: 0.25, chi: 2.20, shells: [1],       val: 1, terminal: true,  max: 1, octet: 2 },
  HP: { sym: 'H⁺', name: 'Ion hydrogen', color: '#FFFFFF', r: 0.18, chi: 2.20, shells: [],      val: 0, terminal: true,  max: 1, octet: 2 },
  C:  { sym: 'C',  name: 'Carbon',     color: '#909090', r: 0.38, chi: 2.55, shells: [2, 4],    val: 4, terminal: false, max: 4, octet: 8 },
  N:  { sym: 'N',  name: 'Nitrogen',   color: '#3050F8', r: 0.36, chi: 3.04, shells: [2, 5],    val: 5, terminal: false, max: 3, octet: 8 },
  O:  { sym: 'O',  name: 'Oxygen',     color: '#FF0D0D', r: 0.34, chi: 3.44, shells: [2, 6],    val: 6, terminal: false, max: 2, octet: 8 },
  F:  { sym: 'F',  name: 'Fluorine',   color: '#90E050', r: 0.30, chi: 3.98, shells: [2, 7],    val: 7, terminal: true,  max: 1, octet: 8 },
  Cl: { sym: 'Cl', name: 'Chlorine',   color: '#1FF01F', r: 0.50, chi: 3.16, shells: [2, 8, 7], val: 7, terminal: true,  max: 1, octet: 8 },
  Na: { sym: 'Na', name: 'Sodium',     color: '#AB5CF2', r: 0.60, chi: 0.93, shells: [2, 8, 1], val: 1, terminal: true,  max: 1, octet: 8, metal: true },
  Mg: { sym: 'Mg', name: 'Magnesium',  color: '#8AFF00', r: 0.55, chi: 1.31, shells: [2, 8, 2], val: 2, terminal: false, max: 2, octet: 8, metal: true },
};
const ORDER = ['H', 'HP', 'C', 'N', 'O', 'F', 'Cl', 'Na', 'Mg'];
const cmp = (a, b) => (a < b ? -1 : a > b ? 1 : 0);
const sym = (e) => ELEMENTS[e].sym;

export function parseEl(s) {
  s = (s || '').trim();
  if (s === 'H+' || s === 'HP' || s === 'H⁺' || s === 'HPlus') return 'HP';
  if (!ELEMENTS[s]) throw new Error('Nguyên tố lạ: ' + s);
  return s;
}
export function elFromCard(id) {
  if (!id || id.startsWith('M-')) return null;
  const d = id.lastIndexOf('-');
  return parseEl(d > 0 ? id.slice(0, d) : id);
}
const pairKey = (a, b) => (ORDER.indexOf(a) <= ORDER.indexOf(b) ? a + '-' + b : b + '-' + a);

// 21 thẻ (mục 6).
export const CARDS = {
  atom: ['H-A', 'H-B', 'H-C', 'H-D', 'O-A', 'O-B', 'C-A', 'C-B', 'N-A', 'N-B', 'Cl-A', 'Cl-B', 'HP-A', 'Na-A', 'Na-B', 'Mg-A'],
  molecule: ['M-H2O-A', 'M-H2O-B', 'M-NH3-A', 'M-HF-A', 'M-CH4-A'],
};
export const ALL_CARDS = [...CARDS.atom, ...CARDS.molecule];

const count = (list) => { const m = {}; for (const x of list) m[x] = (m[x] || 0) + 1; return m; };
const key = (m) => Object.keys(m).sort(cmp).map((k) => k + ':' + m[k]).join(',');
const subset = (a, b) => { for (const k in a) if (!(b[k] >= a[k])) return false; return true; };

// ---------- Cơ sở dữ liệu (đọc từ Resources/Data) ----------

export class Database {
  constructor(mol, ionic, hb) {
    this.molecules = {}; this.order = [];
    for (const m of mol.molecules) { m.atoms.forEach((a) => (a.el = parseEl(a.el))); this.molecules[m.id] = m; this.order.push(m.id); }
    this.ions = Object.fromEntries(ionic.ions.map((i) => [i.id, { ...i, el: parseEl(i.el) }]));
    this.ionic = Object.fromEntries(ionic.compounds.map((c) => [c.id, c]));
    this.moleculeCards = Object.fromEntries((hb?.moleculeCards || []).map((c) => [c.cardId, c.moleculeId]));
    this.hbonds = hb?.pairs || [];
    this.templates = [];
    for (const id of this.order) {
      const m = this.molecules[id];
      if (m.kind === 'moleculeCard') continue; // HF chỉ dùng trên thẻ phân tử
      this.templates.push(this.tpl(m.id, m.formula, m.atoms.map((a) => a.el), m.bonds.map((b) => [b.a, b.b])));
    }
    for (const c of Object.values(this.ionic))
      this.templates.push(this.tpl(c.id, c.formula, c.ions.map((i) => this.ions[i.ion].el), c.links || []));
  }
  tpl(id, formula, atoms, edges) {
    const comp = count(atoms), pairs = count(edges.map(([a, b]) => pairKey(atoms[a], atoms[b])));
    return { id, formula, atomCount: atoms.length, comp, pairs, compKey: key(comp), pairsKey: key(pairs) };
  }
  template(id) { return this.templates.find((t) => t.id === id); }
  formula(id) {
    if (this.molecules[id]) return this.molecules[id].formula;
    if (this.ionic[id]) return this.ionic[id].formula;
    return id;
  }
  hbondPair(a, b) { return this.hbonds.find((p) => (p.a === a && p.b === b) || (p.a === b && p.b === a)); }
}
export const maxDeltaChi = (m) => m.bonds.reduce((x, b) => Math.max(x, Math.abs(ELEMENTS[m.atoms[b.a].el].chi - ELEMENTS[m.atoms[b.b].el].chi)), 0);

// ---------- Đồ thị khoảng cách (mục 8.2) ----------

export class ProximityGraph {
  constructor() { this.connect = 0.085; this.disconnect = 0.105; this.prev = new Set(); }
  build(all) {
    const nodes = all.filter((n) => n.visible);
    const ek = (a, b) => (a < b ? a + '~' + b : b + '~' + a);
    const cand = [];
    for (let i = 0; i < nodes.length; i++)
      for (let j = i + 1; j < nodes.length; j++) {
        const d = Math.hypot(nodes[i].x - nodes[j].x, nodes[i].y - nodes[j].y, (nodes[i].z || 0) - (nodes[j].z || 0));
        const existed = this.prev.has(ek(nodes[i].id, nodes[j].id));
        if (d < this.connect || (existed && d < this.disconnect))
          cand.push({ i, j, d, central: !ELEMENTS[nodes[i].el].terminal || !ELEMENTS[nodes[j].el].terminal, k: cand.length });
      }
    cand.sort((a, b) => (a.central === b.central ? 0 : a.central ? -1 : 1) || a.d - b.d || a.k - b.k);
    const used = new Array(nodes.length).fill(false), accepted = [];
    for (const c of cand) {
      const ti = ELEMENTS[nodes[c.i].el].terminal, tj = ELEMENTS[nodes[c.j].el].terminal;
      if ((ti && used[c.i]) || (tj && used[c.j])) continue;
      if (ti) used[c.i] = true;
      if (tj) used[c.j] = true;
      accepted.push([c.i, c.j]);
    }
    this.prev = new Set(accepted.map(([a, b]) => ek(nodes[a].id, nodes[b].id)));
    const adj = nodes.map(() => []);
    for (const [a, b] of accepted) { adj[a].push(b); adj[b].push(a); }
    const seen = new Array(nodes.length).fill(false), groups = [];
    for (let s = 0; s < nodes.length; s++) {
      if (seen[s]) continue;
      const members = [], q = [s]; seen[s] = true;
      while (q.length) { const u = q.shift(); members.push(u); for (const v of adj[u]) if (!seen[v]) { seen[v] = true; q.push(v); } }
      members.sort((a, b) => a - b);
      const local = new Map(members.map((m, i) => [m, i]));
      const gn = members.map((m) => nodes[m]);
      const edges = accepted.filter(([a, b]) => local.has(a) && local.has(b)).map(([a, b]) => [local.get(a), local.get(b)]);
      let central = -1, best = -1;
      gn.forEach((n, i) => { if (ELEMENTS[n.el].terminal) return; const deg = edges.filter(([a, b]) => a === i || b === i).length; if (deg > best) { best = deg; central = i; } });
      groups.push({ nodes: gn, edges, central, key: gn.map((n) => n.id).sort(cmp).join('|') });
    }
    return groups;
  }
}

// ---------- Bộ kiểm tra (mục 8.3) ----------

export const compLabel = (atoms) => atoms.map(sym).sort(cmp).join('+');

export class Validator {
  constructor(db) { this.db = db; }
  validate(atoms, edges) {
    const r = { label: compLabel(atoms), atoms, edges, candidates: [] };
    if (atoms.length <= 1) return { ...r, state: 'Idle' };
    const comp = count(atoms), pairs = count(edges.map(([a, b]) => pairKey(atoms[a], atoms[b])));
    const ck = key(comp), pk = key(pairs), T = this.db.templates;
    const exact = T.find((t) => t.compKey === ck && t.pairsKey === pk);
    if (exact) return { ...r, state: 'Valid', id: exact.id };
    const same = T.find((t) => t.compKey === ck);
    if (same) return { ...r, state: 'WrongStructure', id: same.id };
    for (let i = 0; i < atoms.length; i++) {
      const info = ELEMENTS[atoms[i]];
      if (info.terminal) continue;
      if (edges.filter(([a, b]) => a === i || b === i).length > info.max) return { ...r, state: 'OverBonded', over: atoms[i] };
    }
    const cands = T.filter((t) => subset(comp, t.comp) && subset(pairs, t.pairs)).map((t) => t.id).sort(cmp);
    if (cands.length) return { ...r, state: 'Incomplete', candidates: cands };
    return { ...r, state: 'Unsupported' };
  }
}
export const stableKey = (r) => [r.state, r.id, (r.candidates || []).join(','), r.over, r.label].join('|');

// ---------- Phản hồi tiếng Việt (mục 8.3) ----------

const orderName = (o) => (o === 3 ? 'ba' : o === 2 ? 'đôi' : 'đơn');
const bondSym = (o) => (o === 3 ? '≡' : o === 2 ? '=' : '–');
export const TITLE = { Valid: 'Đúng', Incomplete: 'Chưa đủ', WrongStructure: 'Sai cấu trúc', OverBonded: 'Sai', Unsupported: 'Ngoài phạm vi', Idle: 'Chờ thẻ' };

export function message(r, db) {
  switch (r.state) {
    case 'Valid': {
      const m = db.molecules[r.id];
      if (m) {
        const g = new Map();
        for (const b of m.bonds) {
          let a = m.atoms[b.a].el, c = m.atoms[b.b].el;
          if (ELEMENTS[a].terminal && !ELEMENTS[c].terminal) [a, c] = [c, a];
          const k = `${orderName(b.order)} ${sym(a)}${bondSym(b.order)}${sym(c)}`;
          g.set(k, (g.get(k) || 0) + 1);
        }
        return `Đã tạo ${m.formula}: ${[...g].map(([k, n]) => `${n} liên kết ${k}`).join(', ')}${m.bonds.some((b) => b.dative) ? ', có liên kết cho–nhận' : ''}.`;
      }
      const c = db.ionic[r.id];
      return `Đã tạo ${c.formula} (sơ đồ ion): ${c.transferVi}.`;
    }
    case 'Incomplete': {
      const out = [];
      if (!r.atoms.some((a) => ELEMENTS[a].metal))
        for (let i = 0; i < r.atoms.length; i++) {
          const info = ELEMENTS[r.atoms[i]];
          if (info.terminal) continue;
          const have = info.val + r.edges.filter(([a, b]) => a === i || b === i).length;
          if (have < info.octet) { out.push(`${info.sym} mới có ${have}/${info.octet} electron, cần thêm ${info.octet - have} liên kết.`); break; }
        }
      out.push('Có thể thành: ' + r.candidates.map((id) => db.formula(id)).join(', ') + '.');
      return out.join(' ');
    }
    case 'WrongStructure': {
      const m = db.molecules[r.id];
      if (m) {
        let ci = -1, bd = 1;
        m.atoms.forEach((_, i) => { const d = m.bonds.filter((b) => b.a === i || b.b === i).length; if (d > bd) { bd = d; ci = i; } });
        if (ci >= 0) return `Đủ nguyên tử của ${m.formula} nhưng sai thứ tự, ${sym(m.atoms[ci].el)} phải ở giữa.`;
      }
      return `Đủ nguyên tử của ${db.formula(r.id)} nhưng nối sai.`;
    }
    case 'OverBonded':
      return { N: 'N chỉ tạo 3 liên kết. Muốn có NH₄⁺, hãy dùng thẻ H⁺.', O: 'O chỉ tạo 2 liên kết. Muốn có H₃O⁺, hãy dùng thẻ H⁺.', C: 'C chỉ tạo 4 liên kết.', Mg: 'Mg chỉ ghép được với 2 thẻ.' }[r.over] || 'Quá nhiều liên kết.';
    case 'Unsupported': return 'Tổ hợp này chưa có trong bài học.';
    default: return 'Đưa các thẻ lại gần nhau để ghép.';
  }
}
export function exploreMessage(el) {
  const i = ELEMENTS[el];
  if (el === 'HP') return 'H⁺ không còn electron, nhận một cặp electron để tạo liên kết cho–nhận.';
  if (i.metal) return `${i.sym}: lớp electron ${i.shells.join(', ')}. Có ${i.val} electron hóa trị, dễ nhường ${i.val} electron.`;
  return `${i.sym}: lớp electron ${i.shells.join(', ')}. Có ${i.val} electron hóa trị, cần thêm ${i.octet - i.val} electron để đạt ${i.octet === 2 ? '2 như He' : 'octet'}.`;
}

// ---------- Nhiệm vụ và trắc nghiệm (mục 10) ----------

export function loadQuiz(db, quiz) {
  db.tasks = quiz.tasks;
  db.questions = quiz.questions;
  db.lessons = quiz.lessons || [];
  db.task = (id) => db.tasks.find((t) => t.taskId === id);
}

/** Chấm một nhiệm vụ ghép thẻ (mục 8.3 "chất trung gian hợp lệ", mục 10.3). */
export class TaskSession {
  constructor(db, task) { this.db = db; this.task = task; this.errors = []; this.done = false; this._last = null; }
  get stars() { const e = this.errors.length; return e <= 0 ? 3 : e === 1 ? 2 : e === 2 ? 1 : 0; }
  get hint() { return Math.min(3, this.errors.length); }
  observe(r) {
    if (this.done || !r) return null;
    if (r.state === 'Idle' || r.state === 'Incomplete') { this._last = null; return null; }
    if (r.state === 'Valid' && this.task.acceptedIds.includes(r.id)) { this.done = true; this.accepted = r.id; return { kind: 'success', id: r.id }; }
    if (r.state === 'Valid' && this._intermediate(r.id)) { this._last = null; return null; }
    const type = r.state === 'Valid' ? 'WrongMolecule' : r.state;
    const k = stableKey(r);
    if (k === this._last) return null;
    this._last = k; this.errors.push(type);
    return { kind: 'error', type, id: r.id };
  }
  observePair(id) {
    if (this.done || !id) return null;
    if (this.task.acceptedIds.includes(id)) { this.done = true; this.accepted = id; return { kind: 'success', id }; }
    const k = 'pair:' + id;
    if (k === this._last) return null;
    this._last = k; this.errors.push('NoHBond');
    return { kind: 'error', type: 'NoHBond', id };
  }
  _intermediate(id) {
    const mine = this.db.template(id); if (!mine) return false;
    return this.task.acceptedIds.some((a) => { const t = this.db.template(a); return t && t.atomCount > mine.atomCount && subset(mine.comp, t.comp) && subset(mine.pairs, t.pairs); });
  }
}
