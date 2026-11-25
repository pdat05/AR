// AR Molecule Builder — bản web chỉ dùng camera (MindAR). Nhận nhiều thẻ in cùng lúc,
// hiện nguyên tử trên từng thẻ, ghép đúng thì hiện phân tử 3D, kèm phản hồi tiếng Việt.
import * as THREE from 'three';
import * as C from './core.js';

const $ = (id) => document.getElementById(id);
const DATA = '../Assets/_Project/Resources/Data/';
const CARDS_IMG = '../Assets/_Project/Resources/Cards/';
const MARKER = 0.06;     // chiều rộng marker = 6 cm = 1 đơn vị anchor
const MOL = 0.03, HOVER = 0.03; // 1 Å = 0,03 m; mô hình nổi 3 cm trên thẻ

function panel(title, msg, retry) {
  $('panel').style.display = 'flex';
  $('pTitle').textContent = title;
  $('pMsg').innerHTML = msg;
  $('panel').querySelector('.spin').style.display = retry ? 'none' : '';
  $('pBtn').style.display = retry ? '' : 'none';
}
const hidePanel = () => ($('panel').style.display = 'none');

const FB_ICON = { Valid: '✓', Incomplete: '…', WrongStructure: '!', OverBonded: '!', Unsupported: '?', Idle: '•', Explore: 'e⁻' };
function feedback(state, title, msg, explore) {
  const fb = $('fb');
  const s = explore ? 'Explore' : state;
  if (fb.dataset.s !== s) { fb.dataset.s = s; $('ico').textContent = explore ? 'e⁻' : (FB_ICON[state] || '•'); }
  if ($('title').textContent !== title) $('title').textContent = title;
  if ($('msg').textContent !== msg) $('msg').textContent = msg;
}

// ---------- Dữ liệu ----------
let db, validator;
try {
  const [m, i, h, q] = await Promise.all(['molecules.json', 'ionic.json', 'hbonds.json', 'quiz.json'].map((f) => fetch(DATA + f).then((r) => r.json())));
  db = new C.Database(m, i, h);
  C.loadQuiz(db, q);
  validator = new C.Validator(db);
} catch (e) {
  show('ar'); panel('Không đọc được dữ liệu', 'Hãy mở trang qua máy chủ (python tools/serve.py).', true);
  $('pBtn').onclick = () => location.reload();
  throw e;
}

// ---------- Lưu trữ (tiến độ, kết quả) ----------
const store = {
  get(k, d) { try { return JSON.parse(localStorage.getItem(k)) ?? d; } catch { return d; } },
  set(k, v) { try { localStorage.setItem(k, JSON.stringify(v)); } catch {} },
};
const progress = store.get('molar.progress', { tasks: {}, answers: {} });
const saveProgress = () => store.set('molar.progress', progress);
const totalStars = () => Object.values(progress.tasks).reduce((a, b) => a + b, 0);
function logResult(r) { const l = store.get('molar.results', []); l.push({ participant: store.get('molar.pid', ''), ...r, timestamp: new Date().toISOString() }); store.set('molar.results', l); }

// ---------- Điều hướng màn hình ----------
let mode = 'assemble';          // explore | assemble | mission
const MODE_NAME = { explore: 'Khám phá', assemble: 'Ghép thẻ', mission: 'Nhiệm vụ' };
function show(id) {
  document.querySelectorAll('.screen').forEach((s) => s.classList.toggle('on', s.id === id));
  const navOn = ['home', 'guide', 'results'].includes(id);
  const nav = $('nav'); if (nav) { nav.style.display = navOn ? 'flex' : 'none'; nav.querySelectorAll('button').forEach((b) => b.classList.toggle('on', b.dataset.page === id)); }
  if (id === 'home') refreshHome();
}
function refreshHome() {
  const el = $('starCount'); if (!el) return;
  el.textContent = totalStars();
  const done = Object.keys(progress.tasks).length;
  $('heroBar').style.width = (done / (db?.tasks?.length || 12)) * 100 + '%';
  $('heroSub').textContent = done ? `${done}/${db.tasks.length} nhiệm vụ đã xong` : 'Đưa camera vào thẻ in để bắt đầu';
}
document.querySelectorAll('[data-page]').forEach((b) => (b.onclick = () => { const p = b.dataset.page; if (p === 'guide') renderGuide(); if (p === 'results') renderResults(); show(p); }));
document.querySelectorAll('[data-go]').forEach((b) => (b.onclick = () => enterMode(b.dataset.go)));
$('back').onclick = () => { if ($('mcq').style.display === 'flex') return closeQuiz(); show('home'); };

function enterMode(m) {
  mode = m;
  $('modeName').textContent = MODE_NAME[m];
  $('mission').style.display = m === 'mission' ? 'block' : 'none';
  $('mcq').style.display = 'none';
  $('fbHint').textContent = '';
  show('ar');
  if (!started) { started = true; start(); }
  if (m === 'mission') startMission();
}
let started = false;

function renderGuide() {
  const steps = [
    'In bộ 21 thẻ 7 × 7 cm đúng tỉ lệ 100%, đặt trên bàn phẳng đủ sáng.',
    'Cho phép camera. Giữ máy cách thẻ 25–40 cm. App nhận tối đa 5 thẻ cùng lúc.',
    '<b>Khám phá:</b> đưa một thẻ vào khung hình để xem lớp electron.',
    '<b>Ghép thẻ:</b> đặt các thẻ sát nhau (tâm cách dưới 8,5 cm), nguyên tử trung tâm ở giữa, ví dụ H – O – H.',
    'Phản hồi: xanh là đúng, vàng là chưa đủ, đỏ là sai, xám là chưa có trong bài học.',
    '<b>Nhiệm vụ:</b> làm 12 nhiệm vụ ghép thẻ rồi 10 câu trắc nghiệm, có chấm sao.',
    'Liên kết hydrogen: đưa hai thẻ phân tử (H₂O, NH₃, HF, CH₄) lại gần nhau.',
  ];
  $('steps').innerHTML = steps.map((s, i) => `<div class="step"><b>${i + 1}.</b> ${s}</div>`).join('');
}
function renderResults() {
  $('pid').value = store.get('molar.pid', '');
  $('pid').onchange = () => store.set('molar.pid', $('pid').value.trim().toUpperCase());
  const recs = store.get('molar.results', []);
  const qs = recs.filter((r) => (r.taskId || '').startsWith('Q'));
  const doneTasks = Object.keys(progress.tasks).length;
  $('stats').innerHTML = `<div class="stat"><b style="color:var(--yellowD)">${totalStars()}</b><span>Sao</span></div>
    <div class="stat"><b style="color:var(--greenD)">${doneTasks}/${db.tasks.length}</b><span>Nhiệm vụ</span></div>
    <div class="stat"><b style="color:var(--blue)">${qs.length ? Math.round(qs.filter((q) => q.stars > 0).length / qs.length * 100) + '%' : '–'}</b><span>Trắc nghiệm</span></div>`;
  $('csvBtn').onclick = () => {
    const cols = ['participant', 'taskId', 'acceptedId', 'attempts', 'errors', 'seconds', 'stars', 'timestamp'];
    const esc = (v) => { const s = Array.isArray(v) ? v.join(';') : String(v ?? ''); return /[",]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s; };
    const csv = '﻿' + [cols.join(','), ...recs.map((r) => cols.map((c) => esc(r[c])).join(','))].join('\n');
    const a = document.createElement('a'); a.href = URL.createObjectURL(new Blob([csv], { type: 'text/csv' })); a.download = 'results.csv'; a.click();
    $('csvPath').textContent = 'Đã tải results.csv';
  };
  $('clearBtn').onclick = () => { if (confirm('Xóa toàn bộ kết quả?')) { store.set('molar.results', []); progress.tasks = {}; progress.answers = {}; saveProgress(); renderResults(); } };
}

// ---------- three.js ----------
const sphereGeo = new THREE.IcosahedronGeometry(1, 2);
const cylGeo = new THREE.CylinderGeometry(1, 1, 1, 12); cylGeo.translate(0, 0.5, 0);
const mats = new Map();
const mat = (c) => { if (!mats.has(c)) mats.set(c, new THREE.MeshStandardMaterial({ color: c, roughness: 0.45 })); return mats.get(c); };
const glow = (c) => new THREE.MeshBasicMaterial({ color: c });
const V = (p) => new THREE.Vector3(p[0], p[1], p[2]);

function sprite(text, color = '#fff', size = 0.42) {
  const cv = document.createElement('canvas'), g = cv.getContext('2d');
  g.font = 'bold 72px Nunito, sans-serif';
  const w = Math.ceil(g.measureText(text).width) + 28;
  cv.width = w; cv.height = 96;
  g.font = 'bold 72px Nunito, sans-serif'; g.textBaseline = 'middle';
  g.lineWidth = 12; g.strokeStyle = 'rgba(0,0,0,.8)'; g.fillStyle = color;
  g.strokeText(text, 14, 50); g.fillText(text, 14, 50);
  const tex = new THREE.CanvasTexture(cv); tex.colorSpace = THREE.SRGBColorSpace;
  const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: tex, depthTest: false, transparent: true }));
  s.scale.set((size * w) / 96, size, 1); s.renderOrder = 10;
  return s;
}
function cylinder(a, b, r, m) {
  const o = new THREE.Mesh(cylGeo, m), d = new THREE.Vector3().subVectors(b, a);
  o.position.copy(a); o.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), d.clone().normalize());
  o.scale.set(r, d.length(), r); return o;
}

/** Nhóm nguyên tử (cầu + nhãn) trong một Group, đơn vị mét, tỉ lệ MOL. */
function atomGroup(el, r, pos, text) {
  const g = new THREE.Group();
  const s = new THREE.Mesh(sphereGeo, mat(C.ELEMENTS[el].color)); s.scale.setScalar(r); g.add(s);
  const l = sprite(text ?? C.ELEMENTS[el].sym, '#fff', 0.4); l.position.y = r + 0.25; g.add(l);
  g.position.copy(pos); return g;
}

function buildMolecule(mol) {
  const content = new THREE.Group(); content.scale.setScalar(MOL);
  const pos = mol.atoms.map((a) => V(a.pos));
  mol.atoms.forEach((a, i) => content.add(atomGroup(a.el, C.ELEMENTS[a.el].r, pos[i])));
  const up = new THREE.Vector3(0, 1, 0);
  for (const b of mol.bonds) {
    const A = pos[b.a], B = pos[b.b], mid = A.clone().add(B).multiplyScalar(0.5), dir = B.clone().sub(A).normalize();
    let side = new THREE.Vector3().crossVectors(new THREE.Vector3().crossVectors(dir, up), dir);
    if (side.lengthSq() < 1e-4) side.set(0, 1, 0); side.normalize();
    const offs = b.order === 1 ? [0] : b.order === 2 ? [-0.12, 0.12] : [-0.16, 0, 0.16];
    const r = b.order === 1 ? 0.08 : 0.056;
    for (const o of offs) {
      const off = side.clone().multiplyScalar(o);
      content.add(cylinder(A.clone().add(off), mid.clone().add(off), r, mat(C.ELEMENTS[mol.atoms[b.a].el].color)));
      content.add(cylinder(mid.clone().add(off), B.clone().add(off), r, mat(C.ELEMENTS[mol.atoms[b.b].el].color)));
    }
  }
  mol.atoms.forEach((a, i) => { // cặp electron riêng
    if (!a.lonePairs) return;
    const dirs = mol.bonds.filter((b) => b.a === i || b.b === i).map((b) => pos[b.a === i ? b.b : b.a].clone().sub(pos[i]).normalize());
    const sum = dirs.reduce((s, d) => s.add(d.clone()), new THREE.Vector3());
    let away = sum.lengthSq() > 1e-4 ? sum.negate().normalize() : new THREE.Vector3(0, 1, 0);
    for (let k = 0; k < a.lonePairs; k++) {
      const dir = away.clone().applyAxisAngle(new THREE.Vector3(0, 0, 1), (k - (a.lonePairs - 1) / 2) * 0.6);
      const perp = new THREE.Vector3().crossVectors(dir, up).normalize().multiplyScalar(0.07);
      for (const sgn of [-1, 1]) {
        const dot = new THREE.Mesh(sphereGeo, glow('#ffd84a')); dot.scale.setScalar(0.055);
        dot.position.copy(pos[i]).add(dir.clone().multiplyScalar(C.ELEMENTS[a.el].r + 0.13)).add(perp.clone().multiplyScalar(sgn));
        content.add(dot);
      }
    }
  });
  if (mol.charge) { const l = sprite('[' + mol.formula + ']', '#ff9c8a', 0.4); l.position.set(0, 1.6, 0); content.add(l); }
  return content;
}
function buildIonic(c) {
  const content = new THREE.Group(); content.scale.setScalar(0.02);
  c.ions.forEach((p) => { const ion = db.ions[p.ion]; content.add(atomGroup(ion.el, ion.radius * 0.6, new THREE.Vector3(p.x, 0, 0), ion.label)); });
  const tag = sprite('Sơ đồ ion', '#cfd8e8', 0.4); tag.position.set(0, -1.6, 0); content.add(tag);
  return content;
}
function buildShells(el) {
  const content = new THREE.Group(); content.scale.setScalar(MOL);
  const info = C.ELEMENTS[el];
  content.add(atomGroup(el, 0.35, new THREE.Vector3()));
  info.shells.forEach((n, k) => {
    const R = 0.8 + 0.55 * k, g = new THREE.Group();
    const ring = new THREE.Mesh(new THREE.TorusGeometry(R, 0.015, 6, 80), glow('#c0d6ff')); ring.rotation.x = Math.PI / 2;
    g.add(ring); g.rotation.x = 0.35;
    const missing = k === info.shells.length - 1 && !info.metal ? Math.max(0, info.octet - n) : 0, total = n + missing;
    for (let e = 0; e < total; e++) {
      const ang = total <= 4 ? (e * 2 * Math.PI) / total : (Math.floor(e / 2) * 2 * Math.PI) / Math.ceil(total / 2) + (e % 2 ? 0.16 : -0.16);
      const dot = new THREE.Mesh(sphereGeo, e < n ? glow('#ffd84a') : new THREE.MeshBasicMaterial({ color: '#fff', transparent: true, opacity: 0.3 }));
      dot.scale.setScalar(e < n ? 0.07 : 0.05); dot.position.set(Math.cos(ang) * R, 0, Math.sin(ang) * R); g.add(dot);
    }
    g.userData.spin = 0.35 / (k + 1); content.add(g);
  });
  return content;
}
function buildAtom(el) { const content = new THREE.Group(); content.scale.setScalar(MOL); content.add(atomGroup(el, C.ELEMENTS[el].r, new THREE.Vector3())); return content; }

// ---------- MindAR ----------
let mindar, anchors = [], cards = [], graph = new C.ProximityGraph();
let unit = MARKER; // mét trên một đơn vị toạ độ anchor (= 6 cm chia cho số pixel ảnh marker)
const RX90 = new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(1, 0, 0), Math.PI / 2);
const Y = new THREE.Vector3(0, 1, 0);

async function start() {
  if (!window.isSecureContext || !navigator.mediaDevices?.getUserMedia) {
    const https = `https://${location.hostname}:8443${location.pathname}`;
    panel('Cần mở bằng https', `Trình duyệt chỉ cho dùng camera trên trang <b>https</b>.<br>Mở: <a href="${https}">${https}</a><br>Thấy cảnh báo thì chọn Nâng cao → Tiếp tục.`, true);
    $('pBtn').style.display = 'none'; started = false; return;
  }
  panel('Đang mở camera…', 'Chọn Cho phép khi trình duyệt hỏi quyền camera.');
  try {
    const s = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' }, audio: false });
    s.getTracks().forEach((t) => t.stop());
  } catch (e) {
    panel('Chưa cho phép camera', 'Bấm ổ khóa cạnh địa chỉ → Camera → Cho phép, rồi Thử lại.<br>iPhone: Cài đặt → Safari → Camera.', true);
    $('pBtn').onclick = start; return;
  }
  panel('Đang tải nhận thẻ…', 'Lần đầu tải dữ liệu 21 thẻ (khoảng 15 MB).');
  try {
    const { MindARThree } = await import('./vendor/mindar-image-three.prod.js');
    mindar = new MindARThree({ container: $('gl'), imageTargetSrc: './cards.mind', maxTrack: 5, uiLoading: 'no', uiScanning: 'no', uiError: 'no' });
    mindar.scene.add(new THREE.HemisphereLight(0xffffff, 0x445566, 1.6));
    const d = new THREE.DirectionalLight(0xffffff, 1.6); d.position.set(0, 1, 1); mindar.scene.add(d);
    cards = C.ALL_CARDS.map((id, i) => {
      const wrapper = new THREE.Group(); wrapper.quaternion.copy(RX90); // tỉ lệ đặt sau khi biết kích thước marker
      const anchor = mindar.addAnchor(i); anchor.group.add(wrapper);
      anchors.push(anchor);
      return { id, el: C.elFromCard(id), molId: id.startsWith('M-') ? db.moleculeCards[id] : null,
               wrapper, pos: new THREE.Vector3(), quat: new THREE.Quaternion(), up: new THREE.Vector3(0, 1, 0), tracked: false,
               atomModel: null, groupModel: null, modelId: null, shell: null };
    });
    await mindar.start();
    // Toạ độ anchor của MindAR theo pixel ảnh marker: đổi 1 pixel = 6 cm / số pixel chiều rộng.
    const dims = mindar.controller?.markerDimensions;
    unit = dims?.[0]?.[0] ? MARKER / dims[0][0] : MARKER; // tỉ lệ wrapper đặt mỗi khung hình trong updateTracking
    hidePanel();
    feedback('Idle', 'Hướng camera vào thẻ', 'Giữ máy cách thẻ 25–40 cm, đủ sáng.');
    renderLoop();
  } catch (e) {
    console.error(e);
    panel('Không mở được nhận thẻ', String(e?.message || e), true);
    $('pBtn').onclick = () => location.reload();
  }
}

const _m = new THREE.Vector3(), _q = new THREE.Quaternion(), _s = new THREE.Vector3(), _inv = new THREE.Quaternion();
let tick = 0;

function renderLoop() {
  mindar.renderer.setAnimationLoop(() => {
    updateTracking();
    if (tick++ % 6 === 0) updateLogic(); // luật mỗi ~0,1 giây
    animateSpin();
    mindar.renderer.render(mindar.scene, mindar.camera);
  });
}

function updateTracking() {
  let n = 0;
  for (let i = 0; i < cards.length; i++) {
    const c = cards[i], a = anchors[i];
    c.tracked = !!a.group.visible;
    if (!c.tracked) continue;
    n++;
    a.group.matrixWorld.decompose(_m, _q, _s);
    c.pos.copy(_m).multiplyScalar(unit);       // vị trí thẻ, mét
    c.quat.copy(_q);                           // hướng anchor của thẻ
    c.up.copy(Y).applyQuaternion(_q).applyQuaternion(RX90); // pháp tuyến thẻ
    // anchor.group của MindAR có sẵn hệ số phóng _s.x; chia lại để con của wrapper dùng đơn vị mét.
    c.wrapper.scale.setScalar(1 / (unit * _s.x));
  }
  $('count').textContent = n + '/5';
  $('dot').classList.toggle('live', n > 0);
}

function clearGroupModels() {
  for (const c of cards) if (c.groupModel) { c.wrapper.remove(c.groupModel); c.groupModel = null; c.modelId = null; }
}

function updateLogic() {
  const trackedAtoms = cards.filter((c) => c.tracked && c.el);
  const trackedMols = cards.filter((c) => c.tracked && c.molId);

  // Chế độ Khám phá: mỗi thẻ nguyên tử hiện lớp electron, không ghép phân tử.
  if (mode === 'explore') {
    clearGroupModels();
    for (const c of cards) { if (c.atomModel) c.atomModel.visible = false; }
    const seen = new Set();
    for (const c of trackedAtoms) { showShell(c, c.el, true); seen.add(c.id); }
    for (const c of cards) if (c.shell && !seen.has(c.id)) c.shell.visible = false;
    if (trackedAtoms.length) { const el = trackedAtoms[0].el, i = C.ELEMENTS[el]; feedback('Idle', `${i.sym} · ${i.name}`, C.exploreMessage(el), true); }
    else feedback('Idle', 'Khám phá', 'Đưa một thẻ nguyên tử vào khung hình.');
    return;
  }

  // Nguyên tử nổi trên từng thẻ đang thấy (ẩn khi thẻ thuộc mô hình nhóm hợp lệ).
  const nodes = trackedAtoms.map((c) => ({ id: c.id, el: c.el, x: c.pos.x, y: c.pos.z, z: c.pos.y, visible: true, card: c }));
  const groups = graph.build(nodes);
  const inValidGroup = new Set();
  clearGroupModels();
  let primary = null;

  for (const g of groups) {
    const atoms = g.nodes.map((n) => n.el), edges = g.edges;
    const r = validator.validate(atoms, edges);
    if (g.nodes.length > 1 && (!primary || g.nodes.length > primary.g.nodes.length)) primary = { g, r };
    if (r.state === 'Valid') {
      g.nodes.forEach((n) => inValidGroup.add(n.card.id));
      const anchorCard = (g.central >= 0 ? g.nodes[g.central] : g.nodes[0]).card;
      // Đặt mô hình trên thẻ neo, ở trung điểm các thẻ, nổi HOVER theo pháp tuyến.
      // Đổi vector lệch (mét, thế giới) sang hệ toạ độ cục bộ của wrapper thẻ neo.
      const centroid = new THREE.Vector3();
      g.nodes.forEach((n) => centroid.add(n.card.pos));
      centroid.divideScalar(g.nodes.length).sub(anchorCard.pos);
      centroid.applyQuaternion(_inv.copy(anchorCard.quat).invert()).applyQuaternion(RX90.clone().invert());
      centroid.y += HOVER;
      const mol = db.molecules[r.id];
      const content = mol ? buildMolecule(mol) : buildIonic(db.ionic[r.id]);
      content.position.copy(centroid);
      anchorCard.wrapper.add(content);
      anchorCard.groupModel = content; anchorCard.modelId = r.id;
    }
  }

  // Nguyên tử trên thẻ chưa thuộc mô hình.
  for (const c of trackedAtoms) {
    const vis = !inValidGroup.has(c.id);
    if (vis && !c.atomModel) { c.atomModel = buildAtom(c.el); c.atomModel.position.y = HOVER * 0.6; c.wrapper.add(c.atomModel); }
    if (c.atomModel) c.atomModel.visible = vis;
  }
  // Ẩn nguyên tử nổi của thẻ không còn thấy.
  for (const c of cards) if (c.el && !c.tracked && c.atomModel) c.atomModel.visible = false;

  // Thẻ phân tử: hiện mô hình phân tử của nó.
  for (const c of trackedMols) {
    if (!c.atomModel) { c.atomModel = buildMolecule(db.molecules[c.molId]); c.atomModel.position.y = HOVER; c.wrapper.add(c.atomModel); }
    c.atomModel.visible = true;
  }
  for (const c of cards) if (c.molId && !c.tracked && c.atomModel) c.atomModel.visible = false;

  // Chấm nhiệm vụ (nếu đang ở chế độ Nhiệm vụ).
  let hbPair = null;
  if (trackedMols.length === 2) hbPair = db.hbondPair(trackedMols[0].molId, trackedMols[1].molId);
  if (mode === 'mission' && session && !inQuiz) {
    if (session.task.usesMoleculeCards || /HB/.test((session.task.acceptedIds || [])[0] || '')) { if (hbPair) handleTask(session.observePair(hbPair.id)); }
    else if (primary) handleTask(session.observe(primary.r));
  }

  // Phản hồi (bị toast nhiệm vụ che tạm nếu có).
  if (Date.now() < toastUntil) { }
  else if (primary) feedback(primary.r.state, C.TITLE[primary.r.state] + (primary.r.state === 'Valid' ? ': ' + db.formula(primary.r.id) : ''), C.message(primary.r, db));
  else if (hbPair) feedback(hbPair.hasBond ? 'Valid' : 'Unsupported', (hbPair.hasBond ? 'Có' : 'Không có') + ' liên kết hydrogen', hbPair.explanationVi);
  else if (cards.some((c) => c.tracked)) feedback('Idle', 'Chờ thẻ', 'Đưa các thẻ lại gần nhau để ghép.');
  else feedback('Idle', 'Hướng camera vào thẻ', 'Giữ máy cách thẻ 25–40 cm, đủ sáng.');
}
let toastUntil = 0;
function toast(state, title, msg, sec = 2.5) { toastUntil = 0; feedback(state, title, msg); toastUntil = Date.now() + sec * 1000; }

// Mô hình lớp electron cho chế độ Khám phá (gắn trên thẻ).
function showShell(card, el) {
  for (const c of cards) if (c.atomModel) c.atomModel.visible = false;
  if (card._shellEl !== el) {
    if (card.shell) card.wrapper.remove(card.shell);
    card.shell = buildShells(el); card.shell.position.y = HOVER; card.wrapper.add(card.shell); card._shellEl = el;
  }
  card.shell.visible = true;
}
function hideShell() { for (const c of cards) if (c.shell) c.shell.visible = false; }

function animateSpin() {
  for (const c of cards) {
    const m = c.shell; if (!m || !m.visible) continue;
    m.children.forEach((g) => { if (g.userData.spin) g.rotation.y += g.userData.spin * 0.016; });
  }
}

// ---------- Nhiệm vụ ----------
let session = null, taskIndex = 0, taskStart = 0;
function startMission() { taskIndex = 0; inQuiz = false; $('mcq').style.display = 'none'; startTask(0); }
function startTask(i) {
  taskIndex = i;
  if (i >= db.tasks.length) { openQuiz(); return; }
  const t = db.tasks[i];
  session = new C.TaskSession(db, t); taskStart = Date.now();
  $('mTitle').textContent = `NHIỆM VỤ ${i + 1}/${db.tasks.length}`;
  $('mBar').firstElementChild.style.width = (i / db.tasks.length) * 100 + '%';
  $('mPrompt').textContent = t.promptVi;
  $('mStars').textContent = '★★★';
  $('fbHint').textContent = '';
}
function handleTask(ev) {
  if (!ev) return;
  const s = session, t = s.task;
  if (ev.kind === 'error') {
    const reason = { WrongMolecule: `Đã tạo ${db.formula(ev.id)}, chưa đúng đề bài.`, NoHBond: 'Hai phân tử này không tạo liên kết hydrogen.', OverBonded: 'Có nguyên tử vượt số liên kết.', WrongStructure: 'Đủ nguyên tử nhưng nối sai thứ tự.' }[ev.type] || 'Tổ hợp này chưa có trong bài học.';
    toast('WrongStructure', 'Chưa đúng, thử lại nhé!', reason);
    $('fbHint').textContent = s.hint ? `Gợi ý ${s.hint}: ${t.hintsVi[s.hint - 1]}` : '';
    $('mStars').textContent = '★'.repeat(s.stars) + '☆'.repeat(3 - s.stars);
  } else {
    progress.tasks[t.taskId] = Math.max(progress.tasks[t.taskId] ?? 0, s.stars); saveProgress();
    logResult({ taskId: t.taskId, acceptedId: s.accepted, attempts: s.errors.length + 1, errors: s.errors, seconds: Math.round((Date.now() - taskStart) / 1000), stars: s.stars });
    $('mBar').firstElementChild.style.width = ((taskIndex + 1) / db.tasks.length) * 100 + '%';
    toast('Valid', `Hoàn thành! ${db.formula(ev.id)}`, `${s.stars} sao · ${s.errors.length} lần sai`, 2.8);
    setTimeout(() => startTask(taskIndex + 1), 2800);
    session = null;
  }
}
$('mSkip').onclick = () => { if (session && !session.done) logResult({ taskId: session.task.taskId, acceptedId: null, attempts: session.errors.length + 1, errors: session.errors, seconds: Math.round((Date.now() - taskStart) / 1000), stars: 0 }); startTask(taskIndex + 1); };
$('mQuiz').onclick = () => openQuiz();

// ---------- Trắc nghiệm ----------
let inQuiz = false, qList = [], qIndex = 0, qRight = 0, qChosen = -1;
const LEVEL = { biet: 'Nhận biết', hieu: 'Thông hiểu', vandung: 'Vận dụng' };
function openQuiz() { inQuiz = true; qList = db.questions; qIndex = 0; qRight = 0; $('mission').style.display = 'none'; $('mcq').style.display = 'flex'; showQuestion(); }
function closeQuiz() { inQuiz = false; $('mcq').style.display = 'none'; show('home'); }
function showQuestion() {
  const box = $('mcq');
  const top = (p) => `<div class="qtop"><span class="chip btn" id="qClose">‹</span><div class="bar"><i style="width:${p}%"></i></div></div>`;
  if (qIndex >= qList.length) {
    const wrong = qList.filter((q) => progress.answers[q.id] === false);
    box.innerHTML = `${top(100)}<div class="sum"><div class="big">${qRight}/${qList.length}</div><h2>${qRight === qList.length ? 'Hoàn hảo!' : qRight * 2 >= qList.length ? 'Làm tốt lắm!' : 'Cố gắng thêm nhé!'}</h2><p class="muted">${wrong.length ? 'Câu cần ôn: ' + wrong.map((q) => q.id).join(', ') : 'Không còn câu sai.'}</p></div><div class="foot"><button class="blk pri" id="qDone">Xong</button></div>`;
    $('qClose').onclick = closeQuiz; $('qDone').onclick = closeQuiz; return;
  }
  const q = qList[qIndex]; qChosen = -1; const qt = Date.now();
  box.innerHTML = `${top((qIndex / qList.length) * 100)}<div class="body"><div class="tag">Câu ${qIndex + 1}/${qList.length} · ${LEVEL[q.level] || ''}</div><h2>${q.promptVi}</h2>
    ${q.options.map((o, k) => `<button class="opt" data-k="${k}"><span class="k">${'ABCD'[k]}</span><span>${o}</span></button>`).join('')}</div>
    <div class="foot" id="qFoot"><button class="blk grn" id="qCheck" disabled style="opacity:.5">Kiểm tra</button></div>`;
  $('qClose').onclick = closeQuiz;
  const opts = [...box.querySelectorAll('.opt')];
  opts.forEach((b) => (b.onclick = () => { if (!$('qCheck')) return; qChosen = +b.dataset.k; opts.forEach((x) => x.classList.toggle('sel', x === b)); $('qCheck').disabled = false; $('qCheck').style.opacity = 1; }));
  $('qCheck').onclick = () => {
    const ok = qChosen === q.answer; if (ok) qRight++;
    progress.answers[q.id] = ok; saveProgress();
    logResult({ taskId: q.id, acceptedId: String(qChosen), attempts: 1, errors: ok ? [] : ['WrongAnswer'], seconds: Math.round((Date.now() - qt) / 1000), stars: ok ? 1 : 0 });
    opts.forEach((x) => { x.classList.remove('sel'); if (+x.dataset.k === q.answer) x.classList.add('right'); else if (+x.dataset.k === qChosen) x.classList.add('wrong'); });
    const foot = $('qFoot'); foot.className = 'foot ' + (ok ? 'ok' : 'bad');
    foot.innerHTML = `<h3>${ok ? 'Chính xác!' : 'Chưa đúng'}</h3><p>${ok ? '' : `Đáp án: <b>${'ABCD'[q.answer]}. ${q.options[q.answer]}</b><br>`}${q.explanationVi}</p><button class="blk ${ok ? 'grn' : 'red'}" id="qNext">Tiếp tục</button>`;
    $('qNext').onclick = () => { qIndex++; showQuestion(); };
  };
}

renderGuide();
show('home');
