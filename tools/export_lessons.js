// Xuất nội dung bài học từ demo/che-do-hoc.html sang lessons.json. Chạy ở thư mục gốc: node tools/export_lessons.js
const fs = require('fs');
const html = fs.readFileSync('demo/che-do-hoc.html', 'utf8');
const from = html.indexOf('const LESSONS = [') + 'const LESSONS ='.length;
const to = html.indexOf('/* ---------- Dữ liệu chất');
const lessons = eval('(' + html.slice(from, to).trim().replace(/;\s*$/, '') + ')');
const out = process.argv[2] || 'Assets/_Project/Resources/Data/lessons.json';
fs.writeFileSync(out, JSON.stringify({ version: 1, lessons }, null, 1));
console.log('Đã ghi', out);
