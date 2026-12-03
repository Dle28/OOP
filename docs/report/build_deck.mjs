import fs from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { Presentation, PresentationFile } from '@oai/artifact-tool';

const SCRIPT_DIR = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.resolve(SCRIPT_DIR, '../..');
const BUILD = path.join(ROOT, '.build-validation/report-40-slides');
const SKILL_DIR = process.env.PRESENTATIONS_SKILL_DIR;
const RUNTIME_PYTHON = process.env.PYTHON ?? 'python3';
const FINAL_PPTX = path.join(SCRIPT_DIR, 'OsSim_Bao_cao_40_slide_hoan_chinh.pptx');
const FONT = 'Noto Sans';
if (!SKILL_DIR) throw new Error('Set PRESENTATIONS_SKILL_DIR to the installed presentations skill directory.');
const C = {
  bg: '#F6F4EF', paper: '#FFFFFF', ink: '#17233B', muted: '#5D687A',
  line: '#D8DDE3', teal: '#187F76', tealLight: '#E2F0EC', blue: '#4779A8',
  blueLight: '#E7EEF5', amber: '#D99A2B', amberLight: '#F8EED8',
  coral: '#C96F52', coralLight: '#F5E7E1', purple: '#7764A6', purpleLight: '#EEEAF5',
  green: '#39765A', greenLight: '#E4F0E8', red: '#A94F40', redLight: '#F5E6E2',
  white: '#FFFFFF', deep: '#0F1A2D', pale: '#EEF0F2', soft: '#B9C2CE'
};
const W = 1280, H = 720;
const pres = Presentation.create({ slideSize: { width: W, height: H } });

function rect(slide, name, x, y, w, h, fill = C.paper, stroke = 'none', sw = 0, radius = 0) {
  return slide.shapes.add({
    geometry: radius ? 'roundRect' : 'rect', name,
    position: { left: x, top: y, width: w, height: h }, fill,
    line: { style: 'solid', fill: stroke, width: sw },
    ...(radius ? { borderRadius: radius } : {})
  });
}
function txt(slide, name, value, x, y, w, h, opts = {}) {
  const s = slide.shapes.add({
    geometry: 'textbox', name,
    position: { left: x, top: y, width: w, height: h },
    fill: 'none', line: { style: 'solid', fill: 'none', width: 0 }
  });
  s.text = value;
  s.text.style = {
    typeface: FONT, fontSize: opts.size ?? 22, bold: opts.bold ?? false,
    color: opts.color ?? C.ink, alignment: opts.align ?? 'left',
    verticalAlignment: opts.valign ?? 'top',
    wrap: 'square', lineSpacing: opts.lineSpacing ?? 1.08,
    insets: opts.insets ?? { top: 0, right: 0, bottom: 0, left: 0 },
    ...(opts.italic ? { italic: true } : {})
  };
  return s;
}
function line(slide, name, x1, y1, x2, y2, color = C.line, width = 2) {
  return slide.shapes.add({
    geometry: 'line', name,
    position: { left: x1, top: y1, width: x2 - x1, height: y2 - y1 },
    fill: 'none', line: { style: 'solid', fill: color, width }
  });
}
function header(slide, section, title, subtitle, n, accent) {
  slide.background.fill = C.bg;
  txt(slide, 'section-label', section.toUpperCase(), 64, 36, 900, 26, { size: 16, bold: true, color: accent });
  txt(slide, 'slide-title', title, 64, 70, 1152, 62, { size: 42, bold: true, color: C.ink });
  if (subtitle) txt(slide, 'slide-subtitle', subtitle, 66, 136, 1140, 38, { size: 20, color: C.muted });
  line(slide, 'title-rule', 64, 187, 1216, 187, C.line, 1);
  line(slide, 'footer-rule', 64, 670, 1216, 670, C.line, 1);
  txt(slide, 'footer', 'OS SIMULATION STUDIO     MI4090', 64, 681, 700, 20, { size: 13, bold: true, color: C.muted });
  txt(slide, 'page-number', String(n).padStart(2, '0'), 1170, 678, 46, 24, { size: 15, bold: true, color: accent, align: 'right' });
}
function node(slide, name, x, y, w, h, title, body, color = C.teal, opts = {}) {
  rect(slide, name, x, y, w, h, opts.fill ?? C.paper, opts.stroke ?? C.line, opts.sw ?? 1.2, opts.radius ?? 8);
  rect(slide, `${name}-accent`, x, y, 6, h, color, 'none', 0, 0);
  txt(slide, `${name}-title`, title, x + 20, y + 12, w - 34, opts.titleH ?? 30, { size: opts.titleSize ?? 20, bold: true, color: opts.titleColor ?? C.ink });
  if (body) txt(slide, `${name}-body`, body, x + 20, y + (opts.bodyY ?? 46), w - 34, h - (opts.bodyY ?? 46) - 10, { size: opts.bodySize ?? 17, color: opts.bodyColor ?? C.muted, lineSpacing: 1.05 });
}
function dot(slide, name, x, y, d, fill) {
  return slide.shapes.add({ geometry: 'ellipse', name, position: { left: x, top: y, width: d, height: d }, fill, line: { style: 'solid', fill: 'none', width: 0 } });
}
function note(slide, sources, extra = '') {
  slide.speakerNotes.text = `Nguồn nội bộ: ${sources.join('; ')}${extra ? `\nGhi chú: ${extra}` : ''}`;
}

// 1. Cover
{
  const s = pres.slides.add(); s.background.fill = C.deep;
  rect(s, 'cover-accent', 64, 78, 8, 520, C.teal, 'none', 0);
  txt(s, 'cover-kicker', 'BÁO CÁO ĐỒ ÁN MI4090', 102, 88, 700, 32, { size: 18, bold: true, color: '#92D4C9' });
  txt(s, 'cover-title', 'Mô phỏng\nhệ điều hành', 98, 156, 850, 172, { size: 58, bold: true, color: C.white, lineSpacing: 0.95 });
  txt(s, 'cover-subtitle', 'Khảo sát, phân tích, thiết kế, cài đặt và kiểm thử', 102, 354, 920, 44, { size: 26, color: '#DEE5EF' });
  txt(s, 'cover-product', 'OS SIMULATION STUDIO', 102, 434, 720, 36, { size: 22, bold: true, color: '#92D4C9' });
  txt(s, 'cover-tech', 'C#  /  WPF  /  .NET 10', 102, 475, 760, 32, { size: 19, color: '#B9C2CE' });
  line(s, 'cover-rule', 102, 562, 1110, 562, '#3A4960', 1);
  txt(s, 'cover-modules', 'CPU scheduling     Process synchronization     Banker     Virtual memory', 102, 584, 1090, 34, { size: 18, color: '#DEE5EF' });
  txt(s, 'cover-date', '01.12.2026', 102, 642, 300, 24, { size: 15, color: '#91A0B5' });
  note(s, ['README.md', 'docs/00-BASELINE.md']);
}

// 2. Scope
{
  const s = pres.slides.add(); header(s, 'Tổng quan', 'Phạm vi và mạch báo cáo', 'Sáu mục trình bày: khảo sát, phân tích, thiết kế, cài đặt, kiểm thử và tự đánh giá.', 2, C.teal);
  txt(s, 'scope-label', 'BỐN MÔ-ĐUN', 70, 218, 440, 26, { size: 16, bold: true, color: C.teal });
  const mods = [
    ['01', 'Lập lịch CPU', 'Gantt, ready queue, thời gian chờ'],
    ['02', 'Đồng bộ tiến trình', 'Producer/Consumer, Dining Philosophers'],
    ['03', 'Cấp phát tài nguyên', 'Banker, Need/Work, safe sequence'],
    ['04', 'Bộ nhớ ảo', 'Dịch địa chỉ, TLB, thay trang, swap']
  ];
  let y = 262;
  for (let i = 0; i < mods.length; i++) {
    const [num, title, detail] = mods[i];
    txt(s, `module-${i}-num`, num, 72, y, 60, 40, { size: 26, bold: true, color: [C.teal,C.blue,C.amber,C.purple][i] });
    txt(s, `module-${i}-title`, title, 142, y, 320, 33, { size: 23, bold: true });
    txt(s, `module-${i}-detail`, detail, 142, y + 36, 370, 42, { size: 18, color: C.muted });
    if (i < mods.length - 1) line(s, `module-${i}-line`, 142, y + 84, 510, y + 84, C.line, 1);
    y += 96;
  }
  txt(s, 'architecture-label', 'KIẾN TRÚC VÀ TRẠNG THÁI', 624, 218, 540, 26, { size: 16, bold: true, color: C.blue });
  node(s, 'scope-wpf', 650, 265, 500, 74, 'OsSim.Wpf', 'Views, ViewModels và playback dùng chung', C.blue, { bodyY: 42, bodySize: 17, titleSize: 21 });
  node(s, 'scope-app', 650, 360, 500, 74, 'OsSim.Application', 'SimulationCatalog tạo session cho từng mô-đun', C.teal, { bodyY: 42, bodySize: 17, titleSize: 21 });
  node(s, 'scope-domain', 650, 455, 500, 74, 'OsSim.Domain', 'Hợp đồng session và luật mô phỏng', C.amber, { bodyY: 42, bodySize: 17, titleSize: 21 });
  line(s, 'scope-connector-1', 900, 339, 900, 360, C.soft, 2);
  line(s, 'scope-connector-2', 900, 434, 900, 455, C.soft, 2);
  txt(s, 'scope-note', 'Phiên chạy trong RAM. Mô phỏng dùng thời gian và tác tử ảo, không tạo tiến trình OS thật.', 650, 559, 500, 58, { size: 18, color: C.muted });
  note(s, ['README.md', 'docs/00-BASELINE.md §§1,3']);
}

// 3. Survey 4W1H
{
  const s = pres.slides.add(); header(s, '1. Khảo sát', '4W1H của OsSim', 'Người dùng và quy trình dưới đây phản ánh mục tiêu thiết kế, chưa phải kết quả phỏng vấn.', 3, C.teal);
  const rows = [
    ['WHO', 'Ai sử dụng?', 'Sinh viên hoặc người học môn Hệ điều hành.'],
    ['WHAT', 'Học nội dung nào?', 'Lập lịch CPU, đồng bộ, Banker và bộ nhớ ảo.'],
    ['WHERE', 'Dùng ở đâu?', 'Ứng dụng desktop WPF trên Windows.'],
    ['WHEN', 'Dùng khi nào?', 'Trong giờ học hoặc lúc tự ôn. Bối cảnh này cần khảo sát xác nhận.'],
    ['HOW', 'Tương tác ra sao?', 'Nhập cấu hình, chọn thuật toán, chạy từng bước, xem trạng thái và chỉ số.']
  ];
  let y = 222;
  for (let i=0;i<rows.length;i++) {
    const [key, q, a] = rows[i];
    txt(s, `survey-key-${i}`, key, 72, y + 8, 110, 30, { size: 17, bold: true, color: C.teal });
    txt(s, `survey-q-${i}`, q, 188, y + 3, 245, 38, { size: 23, bold: true });
    txt(s, `survey-a-${i}`, a, 465, y + 3, 710, 52, { size: 21, color: C.muted });
    if (i < rows.length - 1) line(s, `survey-row-line-${i}`, 72, y + 64, 1176, y + 64, C.line, 1);
    y += 82;
  }
  rect(s, 'survey-hypothesis-bar', 72, 641, 1104, 2, C.teal, 'none', 0);
  txt(s, 'survey-hypothesis', 'Giả thuyết cần xác minh: xem trạng thái đổi theo bước có giúp người học hiểu thuật toán hơn không?', 72, 612, 1104, 30, { size: 18, bold: true, color: C.teal });
  note(s, ['HuongdanXDKHTT_v2026.pdf, trang 6', 'OsSim-Phan-tich-va-thiet-ke-UML.pdf, trang 3–4', 'README.md']);
}

// 4. Four survey outputs from the rubric
{
  const s = pres.slides.add(); header(s, '1. Khảo sát', 'Bốn đầu ra của bước khảo sát', 'A–D theo hướng dẫn MI4090, diễn giải phù hợp với mô phỏng hệ điều hành rời rạc.', 4, C.teal);
  const items = [
    ['A', 'Bài toán & mô hình', 'CPU, đồng bộ, Banker, bộ nhớ ảo; trạng thái và luật chuyển của từng mô-đun.', 'MÔ HÌNH RỜI RẠC', C.teal],
    ['B', 'Giả thiết, đơn vị & biên', 'Thời gian ảo, miền input hợp lệ, thứ tự xử lý và bất biến trạng thái.', 'QUY ƯỚC DOMAIN', C.blue],
    ['C', 'Dữ liệu & nghiệm chuẩn', 'Input mẫu và trace/invariant tham chiếu để đối chiếu kết quả.', 'VÍ DỤ MINH HỌA', C.green],
    ['D', 'Điều khiển & trực quan', 'Start/Pause/Step/Back/Reset; Gantt, wait graph, Banker, frame/TLB/swap.', 'CÓ TRONG UI', C.purple]
  ];
  let y = 214;
  for (let i=0;i<items.length;i++) {
    const [num, title, body, status, statusColor] = items[i];
    txt(s, `out-${i}-num`, num, 70, y + 5, 58, 36, { size: 26, bold: true, color: C.teal });
    txt(s, `out-${i}-title`, title, 138, y + 2, 250, 42, { size: 21, bold: true });
    txt(s, `out-${i}-body`, body, 402, y + 1, 578, 60, { size: 19, color: C.muted });
    txt(s, `out-${i}-status`, status, 1000, y + 4, 178, 48, { size: 15, bold: true, color: statusColor, align: 'right' });
    if (i < items.length-1) line(s, `out-${i}-divider`, 138, y+71, 1178, y+71, C.line, 1);
    y += 103;
  }
  txt(s, 'out-note', 'Nghiệm giải tích không áp dụng trực tiếp. Chưa có phỏng vấn hoặc quan sát thực địa; dữ liệu tiếp theo cần ghi nguồn.', 72, 636, 1090, 26, { size: 17, bold: true, color: C.teal });
  note(s, ['HuongdanXDKHTT_v2026.pdf, trang 5', 'docs/00-BASELINE.md §§1,4–6']);
}

// 5. Functional decomposition
{
  const s = pres.slides.add(); header(s, '2. Phân tích', 'Phân rã chức năng', 'Năm nhánh chức năng dùng chung một vùng điều khiển mô phỏng.', 5, C.blue);
  const root = node(s, 'f0', 470, 214, 340, 64, 'F0  OS Simulation Studio', '', C.ink, { titleSize: 23, fill: '#F0F2F4' });
  const xs = [64, 300, 536, 772, 1008];
  const groups = [
    ['F1  Thao tác chung', 'Nhập và kiểm tra\nĐiều khiển phiên\nXem event, metrics', C.teal],
    ['F2  Lập lịch CPU', 'Chọn policy\nNhập process\nXem Gantt, queue', C.blue],
    ['F3  Đồng bộ', 'Producer/Consumer\nDining Philosophers\nWait graph, deadlock', C.amber],
    ['F4  Banker', 'Safety sequence\nNeed / Work\nThử resource request', C.purple],
    ['F5  Bộ nhớ ảo', 'Dịch địa chỉ\nTLB, thay trang\nFrame, swap', C.coral]
  ];
  line(s, 'f-tree-trunk', 640, 278, 640, 308, C.soft, 2);
  line(s, 'f-tree-bus', 166, 308, 1110, 308, C.soft, 2);
  const cards=[];
  for(let i=0;i<groups.length;i++){
    const [t,b,col]=groups[i];
    line(s, `f-tree-drop-${i}`, xs[i]+104, 308, xs[i]+104, 342, C.soft, 2);
    cards.push(node(s, `fgroup-${i}`, xs[i], 342, 208, 76, t, '', col, { titleSize: 18, titleH: 54, bodyY: 54, fill: C.paper }));
    txt(s, `fgroup-body-${i}`, b, xs[i]+2, 444, 204, 104, { size: 18, color: C.muted, lineSpacing: 1.12 });
  }
  txt(s, 'f-uc-note', '11 thao tác được mô tả trong use case: cấu hình, chọn thuật toán, play/pause, tiến/lùi, reset, xem kết quả, chọn actor, Banker request, overhead và swap.', 72, 584, 1104, 52, { size: 19, color: C.ink });
  note(s, ['OsSim-Phan-tich-va-thiet-ke-UML.pdf, trang 7–10', 'docs/uml/use-cases.puml', 'docs/00-BASELINE.md §5']);
}

// 6. Class diagram
{
  const s = pres.slides.add(); header(s, '2. Phân tích', 'Sơ đồ lớp: module và session', 'Hợp đồng chung tách phần tạo phiên khỏi phần chạy và hiển thị mô phỏng.', 6, C.blue);
  node(s, 'catalog', 462, 215, 356, 70, 'SimulationCatalog', 'Điểm vào của Application', C.blue, { titleSize: 23, bodyY: 42, bodySize: 16 });
  line(s, 'catalog-line', 640, 285, 640, 312, C.soft, 2);
  line(s, 'module-bus', 160, 312, 1120, 312, C.soft, 2);
  const modX = [64, 350, 636, 922];
  const modTitles = ['CpuSchedulingModule', 'SynchronizationModule', 'BankerModule', 'VirtualMemoryModule'];
  const modColors = [C.teal,C.amber,C.purple,C.coral];
  for(let i=0;i<4;i++){
    line(s,`module-drop-${i}`,modX[i]+130,312,modX[i]+130,340,C.soft,2);
    node(s,`class-module-${i}`,modX[i],340,260,88,modTitles[i],i===2?'implements IBankerModule':'implements module contract',modColors[i],{titleSize:18,bodySize:16,bodyY:48});
  }
  txt(s, 'create-session-label', 'CreateSession(input)', 511, 439, 258, 28, { size: 16, bold: true, color: C.muted, align: 'center' });
  line(s, 'create-session-line-top', 640, 428, 640, 436, C.soft, 2);
  line(s, 'create-session-line-bottom', 640, 469, 640, 474, C.soft, 2);
  node(s, 'session-contract', 437, 474, 406, 72, 'ISimulationSession<TSnapshot>', 'Snapshot, StepForward, StepBackward, Reset', C.blue, { titleSize: 21, bodySize: 16, bodyY: 42 });
  line(s, 'session-branch', 640, 546, 640, 562, C.soft, 2);
  line(s, 'session-bus', 318, 562, 962, 562, C.soft, 2);
  line(s, 'session-drop-left', 438, 562, 438, 577, C.soft, 2);
  line(s, 'session-drop-right', 842, 562, 842, 577, C.soft, 2);
  txt(s, 'timeline-session', 'TimelineSimulationSession<T>', 272, 580, 330, 34, { size: 19, bold: true, color: C.teal, align: 'center' });
  txt(s, 'replay-session', 'ReplayableSimulationSession<T>', 680, 580, 330, 34, { size: 19, bold: true, color: C.amber, align: 'center' });
  txt(s, 'class-caption', 'Ba module dùng ISimulationModule<TInput, TSnapshot>. BankerModule dùng IBankerModule và bổ sung TestRequest.', 72, 628, 1104, 28, { size: 17, color: C.muted });
  note(s, ['docs/uml/classes.puml', 'docs/00-BASELINE.md §§7–8', 'src/OsSim.Domain/Simulation/SimulationContracts.cs']);
}

// 7. ERD concept
{
  const s = pres.slides.add(); header(s, '2. Phân tích', 'ERD khái niệm cho lưu lịch sử', 'Đề xuất quan hệ dữ liệu nếu phiên mô phỏng được lưu bền vững trong một phiên bản sau.', 7, C.blue);
  node(s, 'erd-run', 112, 286, 400, 204, 'SimulationRun', 'PK  RunId\nModule\nAlgorithm\nInputData', C.blue, { titleSize: 24, bodySize: 21, bodyY: 61, fill: C.paper });
  node(s, 'erd-step', 768, 286, 400, 204, 'SimulationStep', 'PK, FK  RunId\nPK  Position\nVirtualTime\nSnapshotData\nEventCode', C.teal, { titleSize: 24, bodySize: 20, bodyY: 61, fill: C.paper });
  line(s, 'erd-link', 512, 387, 768, 387, C.ink, 2);
  dot(s, 'erd-one', 520, 380, 14, C.ink);
  txt(s, 'erd-one-label', '1', 520, 344, 20, 24, { size: 18, bold: true, color: C.ink, align: 'center' });
  txt(s, 'erd-many', '0..*', 725, 344, 48, 24, { size: 18, bold: true, color: C.ink, align: 'center' });
  txt(s, 'erd-relation-label', 'có bước', 590, 354, 120, 26, { size: 18, color: C.muted, align: 'center' });
  rect(s, 'erd-status-band', 112, 526, 1056, 72, C.amberLight, 'none', 0, 8);
  txt(s, 'erd-status', 'Trạng thái hiện tại', 138, 542, 225, 28, { size: 19, bold: true, color: C.amber });
  txt(s, 'erd-status-copy', 'Session và history đang ở RAM. Chưa có database hoặc API import/export.', 364, 540, 770, 34, { size: 20, color: C.ink });
  txt(s, 'erd-note', 'Khóa ghép của SimulationStep là (RunId, Position). RunId đồng thời là khóa ngoại về SimulationRun.', 112, 615, 1056, 30, { size: 18, color: C.muted });
  note(s, ['OsSim-Phan-tich-va-thiet-ke-UML.pdf, trang 11', 'README.md', 'docs/00-BASELINE.md §§1,7']);
}

// 8. UI design
{
  const s = pres.slides.add(); header(s, '3. Thiết kế', 'Thiết kế giao diện mô phỏng', 'Một shell và bộ điều khiển chung. Vùng kết quả thay đổi theo mô-đun.', 8, C.amber);
  // Wireframe frame
  rect(s, 'ui-frame', 66, 216, 1148, 400, C.paper, '#BFC7D1', 1.4, 8);
  rect(s, 'ui-sidebar', 66, 216, 206, 400, C.ink, 'none', 0, 8);
  txt(s, 'ui-brand', 'OS SIM', 88, 238, 150, 30, { size: 20, bold: true, color: C.white });
  const nav = [['01','Lập lịch CPU'],['02','Đồng bộ'],['03','Bộ nhớ ảo'],['04','Banker']];
  for(let i=0;i<nav.length;i++){
    const yy=292+i*54;
    if(i===0) rect(s,`ui-nav-active-bg`,78,yy-5,174,42,'#29435A','none',0,6);
    txt(s,`ui-nav-${i}`,`${nav[i][0]}   ${nav[i][1]}`,88,yy,160,30,{size:16,bold:i===0,color:i===0?'#A8DED5':'#D6DCE5'});
  }
  txt(s, 'ui-main-title', 'Lập lịch CPU', 302, 233, 470, 36, { size: 25, bold: true });
  txt(s, 'ui-algo-label', 'Thuật toán', 302, 278, 190, 22, { size: 15, bold: true, color: C.muted });
  rect(s, 'ui-algo-box', 302, 303, 264, 38, C.bg, C.line, 1, 4);
  txt(s, 'ui-algo-value', 'Round Robin', 316, 311, 240, 23, { size: 16, color: C.ink });
  txt(s, 'ui-quantum-label', 'Quantum', 588, 278, 145, 22, { size: 15, bold: true, color: C.muted });
  rect(s, 'ui-quantum-box', 588, 303, 145, 38, C.bg, C.line, 1, 4);
  txt(s, 'ui-quantum-val', '2 đơn vị', 602, 311, 125, 23, { size: 16, color: C.ink });
  txt(s, 'ui-input-label', 'Process input', 302, 359, 300, 24, { size: 16, bold: true, color: C.muted });
  rect(s, 'ui-table', 302, 388, 566, 74, C.bg, C.line, 1, 4);
  txt(s, 'ui-table-head', 'PID       Arrival       Burst       Priority', 318, 396, 535, 21, { size: 15, bold: true, color: C.muted });
  line(s, 'ui-table-line', 314, 423, 855, 423, C.line, 1);
  txt(s, 'ui-table-row1', 'P1             0                3                 1', 318, 430, 535, 22, { size: 15, color: C.ink });
  // playback strip
  rect(s, 'ui-playback', 302, 477, 566, 52, '#EFF3F5', 'none', 0, 6);
  txt(s, 'ui-playback-controls', '|◀       ◀       Phát / Dừng       ▶       Reset', 320, 490, 530, 24, { size: 16, bold: true, color: C.ink, align: 'center' });
  txt(s, 'ui-gantt-label', 'Gantt', 302, 548, 380, 22, { size: 16, bold: true, color: C.muted });
  const gx=302, gy=576, segW=[150,150,130], colors=[C.teal,C.blue,C.amber], names=['P1','P2','P1'];
  for(let i=0;i<3;i++){ rect(s,`ui-gantt-${i}`,gx+segW.slice(0,i).reduce((a,b)=>a+b,0),gy,segW[i],26,colors[i],'none',0,3); txt(s,`ui-gantt-txt-${i}`,names[i],gx+segW.slice(0,i).reduce((a,b)=>a+b,0),gy+3,segW[i],20,{size:15,bold:true,color:C.white,align:'center'}); }
  // right visual zone
  txt(s, 'ui-result-label', 'KẾT QUẢ THEO MÔ-ĐUN', 902, 264, 250, 24, { size: 15, bold: true, color: C.amber });
  line(s, 'ui-result-divider', 890, 296, 890, 596, C.line, 1);
  txt(s, 'ui-results', 'CPU\nGantt, queue, metrics\n\nĐồng bộ\nActor, buffer, wait graph\n\nBanker\nNeed, Work, safe sequence\n\nBộ nhớ\nĐịa chỉ, TLB, frame, swap', 914, 304, 260, 282, { size: 17, color: C.ink, lineSpacing: 1.1 });
  txt(s, 'ui-bottom-note', 'Status luôn có nhãn chữ. Cấu hình, metrics và event log có thể thu gọn khi cần thêm không gian.', 66, 628, 1148, 26, { size: 17, color: C.muted });
  note(s, ['docs/01-UI-UX.md', 'src/OsSim.Wpf/MainWindow.xaml', 'src/OsSim.Wpf/Views/CpuSchedulerView.xaml', 'src/OsSim.Wpf/Views/PlaybackControls.xaml']);
}

// 9. Strategy pattern
{
  const s = pres.slides.add(); header(s, '4. Cài đặt', 'Mẫu Strategy: đổi chính sách mô phỏng', 'Module gọi interface policy. Mỗi thuật toán giữ phần lựa chọn của mình.', 9, C.purple);
  txt(s, 'strategy-cpu-title', 'LẬP LỊCH CPU', 74, 220, 500, 26, { size: 16, bold: true, color: C.teal });
  node(s, 'strategy-cpu-module', 74, 270, 320, 92, 'CpuSchedulingModule', 'tra cứu policy theo CpuAlgorithm', C.teal, { titleSize: 22, bodySize: 18, bodyY: 48 });
  node(s, 'strategy-cpu-interface', 484, 270, 300, 92, 'ICpuSchedulingPolicy', 'SelectNext()\nShouldPreempt()', C.blue, { titleSize: 21, bodySize: 17, bodyY: 48 });
  txt(s, 'strategy-cpu-impl', 'FCFS     SJF     SRTF\nPriority     Round Robin', 856, 284, 320, 64, { size: 19, bold: true, color: C.ink, align: 'center', valign: 'middle' });
  line(s, 'strategy-cpu-l1', 394, 316, 484, 316, C.soft, 2);
  line(s, 'strategy-cpu-l2', 784, 316, 840, 316, C.soft, 2);
  line(s, 'strategy-divider', 74, 388, 1176, 388, C.line, 1);
  txt(s, 'strategy-mem-title', 'THAY TRANG BỘ NHỚ', 74, 414, 500, 26, { size: 16, bold: true, color: C.coral });
  node(s, 'strategy-memory-module', 74, 459, 320, 92, 'VirtualMemoryModule', 'chọn policy thay trang', C.coral, { titleSize: 22, bodySize: 18, bodyY: 48 });
  node(s, 'strategy-memory-interface', 484, 459, 300, 92, 'IPageReplacementPolicy', 'SelectVictim()', C.blue, { titleSize: 20, bodySize: 18, bodyY: 48 });
  txt(s, 'strategy-memory-impl', 'FIFO     LRU\nOptimal     Clock', 856, 474, 320, 64, { size: 19, bold: true, color: C.ink, align: 'center', valign: 'middle' });
  line(s, 'strategy-mem-l1', 394, 505, 484, 505, C.soft, 2);
  line(s, 'strategy-mem-l2', 784, 505, 840, 505, C.soft, 2);
  rect(s, 'strategy-note-bg', 74, 579, 1102, 54, C.purpleLight, 'none', 0, 6);
  txt(s, 'strategy-note', 'Lợi ích: thêm policy mới mà không viết lại session, playback hoặc ViewModel.', 94, 592, 1060, 28, { size: 19, color: C.ink });
  note(s, ['src/OsSim.Domain/Cpu/ICpuSchedulingPolicy.cs', 'src/OsSim.Domain/Cpu/CpuSchedulingPolicies.cs', 'src/OsSim.Domain/Memory/IPageReplacementPolicy.cs', 'src/OsSim.Domain/Memory/PageReplacementPolicies.cs']);
}

// 10. MVVM pattern
{
  const s = pres.slides.add(); header(s, '4. Cài đặt', 'Mẫu MVVM: giao diện không sở hữu luật mô phỏng', 'View bind vào ViewModel. Application tạo phiên. Domain cập nhật snapshot theo lệnh.', 10, C.purple);
  node(s, 'mvvm-view', 106, 230, 295, 98, 'View', 'MainWindow, 4 màn hình mô-đun\nBinding và lệnh người dùng', C.blue, { titleSize: 24, bodySize: 17, bodyY: 49 });
  node(s, 'mvvm-vm', 492, 230, 295, 98, 'ViewModel', 'Parse input, gọi Catalog\nchiếu snapshot sang binding', C.teal, { titleSize: 24, bodySize: 17, bodyY: 49 });
  node(s, 'mvvm-app', 879, 230, 295, 98, 'SimulationCatalog', 'Tạo session theo mô-đun\nkiểm tra request Banker', C.amber, { titleSize: 22, bodySize: 17, bodyY: 49 });
  line(s, 'mvvm-link1', 401, 279, 492, 279, C.soft, 2);
  line(s, 'mvvm-link2', 787, 279, 879, 279, C.soft, 2);
  txt(s, 'mvvm-link-label1', 'binding', 405, 248, 80, 22, { size: 15, color: C.muted, align: 'center' });
  txt(s, 'mvvm-link-label2', 'use case', 792, 248, 80, 22, { size: 15, color: C.muted, align: 'center' });
  node(s, 'mvvm-domain', 879, 388, 295, 116, 'Domain', 'CPU, sync, Banker, memory\nSession, policy, validation', C.purple, { titleSize: 24, bodySize: 18, bodyY: 50 });
  line(s, 'mvvm-app-domain', 1026, 328, 1026, 388, C.soft, 2);
  node(s, 'mvvm-playback', 492, 388, 295, 116, 'PlaybackController<T>', 'Timer, play/pause, step, back, reset\nGọi ISimulationSession', C.coral, { titleSize: 20, bodySize: 17, bodyY: 50 });
  line(s, 'mvvm-playback-link', 640, 328, 640, 388, C.soft, 2);
  txt(s, 'mvvm-binding-flow', 'ViewModel chiếu trạng thái từ Domain thành visual records; animation chỉ phản ánh snapshot hiện tại.', 106, 543, 1068, 44, { size: 19, color: C.ink, align: 'center' });
  rect(s, 'mvvm-note-bg', 106, 605, 1068, 40, C.tealLight, 'none', 0, 6);
  txt(s, 'mvvm-note', 'Minh chứng: MainWindowViewModel kế thừa ObservableObject và dùng [ObservableProperty], [RelayCommand].', 122, 613, 1036, 24, { size: 17, bold: true, color: C.teal });
  note(s, ['src/OsSim.Wpf/ViewModels/MainWindowViewModel.cs', 'src/OsSim.Wpf/Playback/PlaybackController.cs', 'src/OsSim.Wpf/App.xaml.cs', 'docs/uml/components.puml']);
}

// 11. Testing checklist
{
  const s = pres.slides.add(); header(s, '5. Kiểm thử', 'Checklist kiểm thử theo mô-đun', 'Các ca dưới đây là tiêu chí nghiệm thu. Mã có test tương ứng ở một phần phạm vi, kết quả chưa chạy.', 11, C.coral);
  const cols = [72, 318, 780];
  txt(s, 'test-col-1', 'KHU VỰC', cols[0], 218, 220, 24, { size: 15, bold: true, color: C.coral });
  txt(s, 'test-col-2', 'CA CẦN KIỂM', cols[1], 218, 430, 24, { size: 15, bold: true, color: C.coral });
  txt(s, 'test-col-3', 'BẰNG CHỨNG MONG ĐỢI', cols[2], 218, 390, 24, { size: 15, bold: true, color: C.coral });
  const rows = [
    ['CPU', 'FCFS, SRTF, RR ở biên quantum, CPU idle, overhead và input sai.', 'Gantt, metrics, trạng thái, lỗi có kiểu.'],
    ['Đồng bộ', 'Buffer đầy/rỗng, FIFO wake-up, deadlock, chọn actor và rewind.', 'Snapshot, wait graph, cycle và history đúng.'],
    ['Banker', 'Safe/unsafe, Need ≤ Work, request Granted/Wait/WouldBeUnsafe.', 'Safe sequence đúng, request không đổi phiên gốc.'],
    ['Bộ nhớ', 'VPN/offset, TLB hit, page-table hit, page fault, 4 policy, swap.', 'Mapping, frame, TLB và metrics nhất quán.'],
    ['Session / tích hợp', 'Forward/back/reset, lỗi command, branch sau rewind, điều hướng.', 'Cùng input cho cùng trace; UI chỉ chiếu snapshot.']
  ];
  let yy=253;
  for(let i=0;i<rows.length;i++){
    const [a,b,c]=rows[i];
    txt(s,`test-area-${i}`,a,cols[0],yy,220,34,{size:21,bold:true,color:[C.teal,C.amber,C.purple,C.coral,C.blue][i]});
    txt(s,`test-check-${i}`,b,cols[1],yy,430,54,{size:18,color:C.ink});
    txt(s,`test-evidence-${i}`,c,cols[2],yy,390,54,{size:18,color:C.muted});
    if(i<rows.length-1) line(s,`test-divider-${i}`,72,yy+65,1176,yy+65,C.line,1);
    yy+=72;
  }
  rect(s, 'test-warning', 72, 648, 1104, 4, C.coral, 'none', 0);
  txt(s, 'test-count', 'Trong source có 26 test case khai báo. Chưa xác minh trạng thái PASS bằng lần chạy mới.', 72, 614, 1104, 28, { size: 18, bold: true, color: C.coral });
  note(s, ['tests/OsSim.Domain.Tests/CpuSchedulingTests.cs', 'tests/OsSim.Domain.Tests/SynchronizationTests.cs', 'tests/OsSim.Domain.Tests/VirtualMemoryTests.cs', 'tests/OsSim.Application.Tests/SimulationCatalogTests.cs', 'docs/00-BASELINE.md §12']);
}

// 12. Review summary
{
  const s = pres.slides.add(); header(s, '6. Rà soát checklist', 'Tự đánh giá lần 1: chưa chấm điểm', 'Áp checklist KHTT vào repo OsSim. Cột trạng thái phản ánh bằng chứng đã đọc, không thay kết quả bảo vệ.', 12, C.blue);
  const stats = [
    ['01', 'Có minh chứng', '4.3  Kiến trúc phân tầng và Domain không phụ thuộc WPF', C.green, C.greenLight],
    ['13', 'Một phần', 'Có tài liệu hoặc code, còn thiếu điều kiện chạy, đối chiếu hoặc phân công', C.blue, C.blueLight],
    ['05', 'Còn thiếu', 'Preset / benchmark, config-seed, GoF đủ số lượng, fault-injection và debug live', C.coral, C.coralLight],
    ['01', 'Lệch phạm vi', '3.1  Công thức và đơn vị KHTT không khớp mô phỏng OS rời rạc', C.amber, C.amberLight]
  ];
  let y=226;
  for(let i=0;i<stats.length;i++){
    const [num,title,body,color,light]=stats[i];
    rect(s,`review-band-${i}`,72,y,1104,80,light,'none',0,7);
    txt(s,`review-num-${i}`,num,90,y+16,75,43,{size:32,bold:true,color});
    txt(s,`review-title-${i}`,title,186,y+11,235,28,{size:19,bold:true,color});
    txt(s,`review-body-${i}`,body,430,y+11,724,53,{size:18,color:C.ink});
    y+=92;
  }
  txt(s, 'review-no-score', 'Điểm nhóm, điểm từng tiêu chí và hệ số đóng góp để trống vì chưa chạy demo, chưa có xác nhận thành viên và chưa đối chiếu Git blame.', 72, 604, 1104, 44, { size: 17, bold: true, color: C.ink });
  note(s, ['Checklist_BTL_KHTT_v2026.pdf, trang 1–3', 'docs/00-BASELINE.md', 'README.md', 'Git log của OOP, 2 commit trên main']);
}

// 13. Prioritized actions
{
  const s = pres.slides.add(); header(s, '6. Rà soát checklist', 'Việc cần chốt trước khi bảo vệ', 'Bốn việc dưới đây đóng các khoảng trống lớn nhất trong lần tự rà soát.', 13, C.blue);
  const actions = [
    ['01', 'Xác minh nhu cầu', 'Lấy phản hồi người học, quan sát thực hành và ghi nguồn dữ liệu. Nếu không khảo sát thực địa, nêu rõ giới hạn.'],
    ['02', 'Đối chiếu phạm vi rubric', 'Hỏi giảng viên cách áp tiêu chí phương trình, đơn vị và benchmark N cho đề tài mô phỏng OS.'],
    ['03', 'Chạy và lưu bằng chứng test', 'Chạy test suite, lưu kết quả PASS/FAIL. Bổ sung test Banker, integration và các ca lỗi còn trống.'],
    ['04', 'Hoàn thiện minh chứng nhóm', 'Kiểm tra Git blame và phân công. Chuẩn bị demo 3-5 phút, clean-room build và phần giải thích live pattern.']
  ];
  let y=232;
  for(let i=0;i<actions.length;i++){
    const [n,title,body]=actions[i];
    txt(s,`action-num-${i}`,n,76,y+4,62,36,{size:27,bold:true,color:[C.teal,C.amber,C.coral,C.purple][i]});
    txt(s,`action-title-${i}`,title,150,y,340,34,{size:22,bold:true});
    txt(s,`action-body-${i}`,body,494,y,652,62,{size:19,color:C.muted});
    if(i<actions.length-1) line(s,`action-divider-${i}`,150,y+78,1146,y+78,C.line,1);
    y+=97;
  }
  rect(s, 'action-basis', 76, 630, 1070, 30, C.blueLight, 'none', 0, 4);
  txt(s, 'action-basis-copy', 'Repo hiện ghi nhận 2 commit trên nhánh main. Chưa thấy video demo hoặc hồ sơ khảo sát thực địa.', 92, 635, 1040, 22, { size: 16, bold: true, color: C.blue });
  note(s, ['Checklist_BTL_KHTT_v2026.pdf', 'tests/', 'README.md', 'Git log của OOP']);
}

// 14. Survey output A: problem and model
{
  const s = pres.slides.add(); header(s, '1. Khảo sát, đầu ra A', 'Mô hình trạng thái và luật chuyển', 'Diễn giải đầu ra mô hình toán học thành quy tắc rời rạc, theo đúng miền của hệ điều hành.', 14, C.teal);
  txt(s,'model-a-h1','MÔ-ĐUN',78,211,170,22,{size:15,bold:true,color:C.teal});
  txt(s,'model-a-h2','TRẠNG THÁI / INPUT',270,211,350,22,{size:15,bold:true,color:C.teal});
  txt(s,'model-a-h3','LUẬT CHUYỂN / OUTPUT',648,211,510,22,{size:15,bold:true,color:C.teal});
  const rows=[
    ['CPU','Process i: arrival, burst, remaining; ready queue.','remaining_i(t+Δt)=max(0, remaining_i(t)−Δt). Policy chọn process tiếp theo.'],
    ['Đồng bộ','Actor state; buffer occupancy n và capacity k.','Produce khi n<k; consume khi n>0. Signal chuyển actor Blocked sang Ready.'],
    ['Banker','Available, Allocation, Max, Need, Work và Finish.','Need=Max−Allocation. Nếu Need_i≤Work thì Work′=Work+Allocation_i.'],
    ['Bộ nhớ ảo','Virtual address VA, page size, frame, page table và TLB.','VPN=floor(VA/pageSize); offset=VA mod pageSize. Miss áp dụng policy thay trang.']
  ];
  let y=242;
  for(let i=0;i<rows.length;i++){
    const [module,input,state]=rows[i];
    txt(s,`model-a-module-${i}`,module,78,y+4,170,32,{size:20,bold:true,color:[C.teal,C.amber,C.purple,C.coral][i]});
    txt(s,`model-a-input-${i}`,input,270,y,350,56,{size:17,bold:true,color:C.ink});
    txt(s,`model-a-state-${i}`,state,648,y,510,58,{size:17,color:C.muted});
    if(i<rows.length-1) line(s,`model-a-line-${i}`,78,y+69,1158,y+69,C.line,1);
    y+=82;
  }
  rect(s,'model-a-note-bg',78,591,1080,56,C.tealLight,'none',0,5);
  txt(s,'model-a-note','Mô hình là rời rạc và xác định theo input. Actor và process chỉ là đối tượng mô phỏng; ứng dụng không chạy process/thread thật của hệ điều hành.',94,600,1048,40,{size:16,bold:true,color:C.teal});
  note(s,['HuongdanXDKHTT_v2026.pdf, trang 5–6','docs/00-BASELINE.md §§1,4']);
}

// 15. Survey output B: assumptions, units and boundaries
{
  const s = pres.slides.add(); header(s, '1. Khảo sát, đầu ra B', 'Giả thiết, đơn vị và điều kiện biên', 'Xác định trạng thái khởi tạo, miền input và invariant để kiểm tra từng bước.', 15, C.teal);
  const x=[72,260,718];
  txt(s,'model-b-h1','MÔ-ĐUN',x[0],216,170,22,{size:15,bold:true,color:C.teal});
  txt(s,'model-b-h2','GIẢ THIẾT / ĐƠN VỊ',x[1],216,420,22,{size:15,bold:true,color:C.teal});
  txt(s,'model-b-h3','BIÊN / BẤT BIẾN',x[2],216,440,22,{size:15,bold:true,color:C.teal});
  const rows=[
    ['CPU','t=0; mọi process ở New, remaining=burst. Arrival ≥ 0, burst > 0; quantum > 0 với RR.','Hòa theo arrival rồi thứ tự nhập. Idle và context switch có đoạn riêng trong Gantt.'],
    ['Đồng bộ','Buffer bắt đầu rỗng; capacity ≥ 1. Actor ảo chạy theo bước nguyên tử.','0 ≤ số item ≤ capacity. Còn việc nhưng không actor Ready thì deadlock.'],
    ['Banker','Vector tài nguyên không âm và cùng chiều. Work khởi đầu bằng Available; Finish=false.','Chỉ cấp request nếu request ≤ Need, request ≤ Available và trạng thái giả định vẫn Safe.'],
    ['Bộ nhớ','Page size là lũy thừa 2; địa chỉ nằm trong số bit đã cấu hình; TLB capacity từ 0 đến giới hạn.','VPN/offset tách từ VA. Eviction xóa mapping cũ; TLB hit, page-table hit và page fault riêng.']
  ];
  let y=247;
  for(let i=0;i<rows.length;i++){
    const [module,assumption,boundary]=rows[i];
    txt(s,`model-b-module-${i}`,module,x[0],y+4,170,30,{size:20,bold:true,color:[C.teal,C.amber,C.purple,C.coral][i]});
    txt(s,`model-b-assumption-${i}`,assumption,x[1],y,420,56,{size:17,color:C.ink});
    txt(s,`model-b-boundary-${i}`,boundary,x[2],y,440,56,{size:17,color:C.muted});
    if(i<rows.length-1) line(s,`model-b-line-${i}`,72,y+64,1168,y+64,C.line,1);
    y+=78;
  }
  rect(s,'model-b-note-bg',72,582,1096,70,C.amberLight,'none',0,6);
  txt(s,'model-b-note','Đơn vị theo mô-đun: thời gian ảo, số lượng tài nguyên, bit/byte, page/frame. Đề tài không có hệ SI chung hay điều kiện biên của phương trình liên tục; tiêu chí 3.1 cần thống nhất với giảng viên.',88,593,1064,50,{size:16,bold:true,color:C.ink});
  note(s,['HuongdanXDKHTT_v2026.pdf, trang 5–7','docs/00-BASELINE.md §§1,4']);
}

// 16. Survey output C: input data and reference results
{
  const s = pres.slides.add(); header(s, '1. Khảo sát, đầu ra C', 'Dữ liệu mẫu và kết quả tham chiếu', 'Dùng trace/invariant kiểm tra thay nghiệm giải tích. Các ca dưới đây chưa chạy trong lần rà soát.', 16, C.teal);
  const x=[72,268,690];
  txt(s,'data-h1','MÔ-ĐUN',x[0],220,180,23,{size:15,bold:true,color:C.teal});
  txt(s,'data-h2','INPUT MẪU',x[1],220,390,23,{size:15,bold:true,color:C.teal});
  txt(s,'data-h3','TRACE / INVARIANT THAM CHIẾU',x[2],220,448,23,{size:15,bold:true,color:C.teal});
  const rows=[
    ['CPU','P1: arrival 0, burst 3\nP2: arrival 0, burst 2\nRR quantum 2','Gantt: P1 0-2; P2 2-4; P1 4-5.'],
    ['Đồng bộ','Buffer 1 ô\n1 producer, 1 consumer\nMỗi actor tạo 1 sản phẩm','Buffer luôn trong [0,1]; cuối trace buffer rỗng, đủ 1 sản phẩm được tiêu thụ.'],
    ['Banker','Available (3,3,2)\nAllocation: P0 010, P1 200, P2 302, P3 211, P4 002\nMax: P0 753, P1 322, P2 902, P3 222, P4 433','Safe sequence tham chiếu: P1, P3, P4, P0, P2.'],
    ['Bộ nhớ','VA 0x1234, 16 bit\nPage size 1024 byte','VPN = 4, offset = 564.']
  ];
  let y=258;
  for(let i=0;i<rows.length;i++){
    const [a,b,c]=rows[i];
    txt(s,`data-a-${i}`,a,x[0],y+4,180,30,{size:21,bold:true,color:[C.teal,C.amber,C.purple,C.coral][i]});
    txt(s,`data-b-${i}`,b,x[1],y,390,68,{size:i===2?15:17,color:C.ink});
    txt(s,`data-c-${i}`,c,x[2],y,448,68,{size:17,color:C.muted});
    if(i<rows.length-1) line(s,`data-line-${i}`,72,y+75,1168,y+75,C.line,1);
    y+=88;
  }
  rect(s,'data-warning-bg',72,628,1096,30,C.amberLight,'none',0,4);
  txt(s,'data-warning','Đây là bộ dữ liệu minh họa và kết quả tính tay để kiểm tra; chưa có log thực thi hoặc khảo sát người học.',86,633,1068,21,{size:16,bold:true,color:C.amber});
  note(s,['HuongdanXDKHTT_v2026.pdf, trang 5–7','docs/00-BASELINE.md §4']);
}

// 17. Survey output D: controls and visuals
{
  const s = pres.slides.add(); header(s, '1. Khảo sát, đầu ra D', 'Kịch bản điều khiển và trực quan hóa', 'Điều khiển phiên dùng chung, vùng kết quả phản ánh snapshot của từng mô-đun.', 17, C.teal);
  rect(s,'controls-band',72,218,1096,92,C.blueLight,'none',0,7);
  txt(s,'controls-title','ĐIỀU KHIỂN PHIÊN',92,232,210,24,{size:15,bold:true,color:C.blue});
  const controls=['Đầu','Phát / Tạm dừng','Lùi bước','Tiến bước','Đặt lại'];
  for(let i=0;i<controls.length;i++){
    const xx=92+i*212;
    dot(s,`control-dot-${i}`,xx,264,22,[C.teal,C.blue,C.purple,C.amber,C.coral][i]);
    txt(s,`control-label-${i}`,controls[i],xx+32,263,170,24,{size:17,bold:true,color:C.ink});
  }
  const cards=[
    ['CPU','Gantt\nReady queue\nMetrics + event',C.teal],
    ['Đồng bộ','Actor, buffer, resource\nWait-for graph\nDeadlock cycle',C.amber],
    ['Banker','Allocation / Need matrix\nRAG + safe sequence\nRequest result',C.purple],
    ['Bộ nhớ ảo','Address translation\nFrames + TLB\nSwap + page fault',C.coral]
  ];
  const xs=[72,350,628,906];
  for(let i=0;i<cards.length;i++){
    const [title,body,color]=cards[i];
    node(s,`control-result-${i}`,xs[i],350,262,190,title,body,color,{titleSize:22,bodySize:17,bodyY:54});
  }
  txt(s,'control-note','Đây là đầu ra theo thiết kế UI/UX trong repo. Thói quen và khó khăn thực tế của người học vẫn cần khảo sát.',72,585,1096,46,{size:18,bold:true,color:C.ink});
  note(s,['HuongdanXDKHTT_v2026.pdf, trang 5','docs/01-UI-UX.md','docs/00-BASELINE.md §§5–6']);
}

// 18. Use case detail
{
  const s = pres.slides.add(); header(s, '2. Phân tích, use case', 'Danh mục 11 thao tác người học', 'Các use case tạo thành luồng cấu hình, điều khiển phiên và xem trạng thái.', 18, C.blue);
  const groups=[
    ['CẤU HÌNH','Configure simulation\nChoose algorithm / scenario\nConfigure context-switch overhead',C.teal],
    ['ĐIỀU KHIỂN','Play / pause\nStep forward / backward\nReset simulation',C.blue],
    ['QUAN SÁT','Inspect timeline, state, metrics\nChoose runnable actor\nInspect Banker safety sequence\nTest resource request\nInspect swap-in / swap-out',C.purple]
  ];
  const gx=[72,448,824];
  for(let i=0;i<groups.length;i++){
    const [title,body,color]=groups[i];
    rect(s,`uc-rule-${i}`,gx[i],233,5,338,color,'none',0);
    txt(s,`uc-title-${i}`,title,gx[i]+22,232,330,30,{size:17,bold:true,color});
    txt(s,`uc-body-${i}`,body,gx[i]+22,282,330,270,{size:20,color:C.ink,lineSpacing:1.18});
  }
  rect(s,'uc-link-bg',72,600,1096,46,C.blueLight,'none',0,6);
  txt(s,'uc-link','Hợp đồng session nhận lệnh chung. Module tương ứng xác thực input và trả snapshot, event hoặc lỗi.',90,611,1060,25,{size:18,bold:true,color:C.blue});
  note(s,['docs/uml/use-cases.puml','docs/00-BASELINE.md §§5,9']);
}

// 19. Session contract detail
{
  const s = pres.slides.add(); header(s, '2. Phân tích, sơ đồ lớp', 'Hợp đồng session và hai kiểu chạy', 'Snapshot là kết quả đọc được. Session giữ vị trí và lịch sử chuyển trạng thái.', 19, C.blue);
  node(s,'session-api',390,220,500,94,'ISimulationSession<TSnapshot>','CurrentSnapshot  |  StepPosition  |  StepCount?\nStepForward  |  StepBackward  |  Reset',C.blue,{titleSize:22,bodySize:17,bodyY:48});
  line(s,'session-api-link',640,314,640,347,C.soft,2);
  line(s,'session-api-bus',260,347,1020,347,C.soft,2);
  line(s,'session-api-left',260,347,260,373,C.soft,2);
  line(s,'session-api-right',1020,347,1020,373,C.soft,2);
  node(s,'timeline-type',82,373,360,126,'TimelineSimulationSession<T>','Trace cố định; có tổng số bước.\nLùi và phát lại snapshot đã tạo.',C.teal,{titleSize:20,bodySize:18,bodyY:50});
  node(s,'replay-type',838,373,360,126,'ReplayableSimulationSession<T>','Trace sinh theo lệnh actor.\nKhông biết trước số bước tương lai.',C.amber,{titleSize:20,bodySize:18,bodyY:50});
  txt(s,'session-rules-title','QUY TẮC PHIÊN',82,538,330,24,{size:16,bold:true,color:C.blue});
  txt(s,'session-rules','Lệnh sai không đổi snapshot. Reset quay về đầu. Sau rewind, nhánh mới chỉ thay lịch sử khi transition thành công.',82,570,1115,58,{size:19,color:C.ink});
  note(s,['src/OsSim.Domain/Simulation/SimulationContracts.cs','src/OsSim.Domain/Simulation/TimelineSimulationSession.cs','src/OsSim.Domain/Simulation/ReplayableSimulationSession.cs']);
}

// 20. ERD detail
{
  const s = pres.slides.add(); header(s, '2. Phân tích, dữ liệu', 'Thuộc tính và khóa của ERD đề xuất', 'Lược đồ phù hợp với lịch sử phiên nếu hệ thống bổ sung lưu trữ bền vững.', 20, C.blue);
  node(s,'run-detail',92,242,480,234,'SimulationRun','PK  RunId\nModule\nAlgorithm\nInputData\nCreatedAt (đề xuất)',C.blue,{titleSize:24,bodySize:19,bodyY:58});
  node(s,'step-detail',708,242,480,234,'SimulationStep','PK, FK  RunId\nPK  Position\nVirtualTime\nSnapshotData\nEventCode',C.teal,{titleSize:24,bodySize:19,bodyY:58});
  line(s,'erd-detail-link',572,357,708,357,C.ink,2);
  txt(s,'erd-detail-cardinality','1  :  0..*',594,320,96,24,{size:17,bold:true,color:C.ink,align:'center'});
  txt(s,'erd-detail-rel','một phiên có nhiều bước',570,386,140,40,{size:15,color:C.muted,align:'center'});
  rect(s,'erd-detail-note-bg',92,519,1096,90,C.amberLight,'none',0,7);
  txt(s,'erd-detail-note','Trạng thái hiện tại',114,536,220,25,{size:18,bold:true,color:C.amber});
  txt(s,'erd-detail-copy','Chưa có database, repository hoặc import/export. ERD là đề xuất. SnapshotData cần thống nhất định dạng trước khi cài persistence.',354,533,800,57,{size:18,color:C.ink});
  txt(s,'erd-detail-pk','Khóa ghép của SimulationStep: (RunId, Position). RunId đồng thời là khóa ngoại.',92,621,1096,26,{size:17,color:C.muted});
  note(s,['OsSim-Phan-tich-va-thiet-ke-UML.pdf, trang 11','README.md','docs/00-BASELINE.md §§1,7']);
}

// 21. UI shell details
{
  const s = pres.slides.add(); header(s, '3. Thiết kế, giao diện', 'Shell dùng chung và trách nhiệm khu vực', 'Cấu hình, điều khiển và phần giải thích giữ vị trí ổn định khi đổi mô-đun.', 21, C.amber);
  const rows=[
    ['Sidebar','Điều hướng bốn mô-đun; trạng thái chọn phản ánh SelectedArea.',C.blue],
    ['App bar','Tên phòng lab và ngữ cảnh chung; không chạy nghiệp vụ mô phỏng.',C.teal],
    ['Configuration','Kịch bản mẫu; input, policy và tham số riêng của mô-đun.',C.amber],
    ['Playback','Đầu, lùi, phát/tạm dừng, tiến, reset và nhịp phát.',C.purple],
    ['Workspace','Visual theo snapshot, metrics và nhật ký có thể thu gọn.',C.coral]
  ];
  let y=222;
  for(let i=0;i<rows.length;i++){
    const [a,b,color]=rows[i];
    rect(s,`ui-detail-accent-${i}`,72,y,5,58,color,'none',0);
    txt(s,`ui-detail-a-${i}`,a,96,y+6,220,28,{size:21,bold:true,color});
    txt(s,`ui-detail-b-${i}`,b,336,y+6,820,45,{size:19,color:C.ink});
    if(i<rows.length-1) line(s,`ui-detail-line-${i}`,96,y+66,1156,y+66,C.line,1);
    y+=82;
  }
  txt(s,'ui-shell-caption','Một shell chung, bốn ViewModel phiên riêng. Điều hướng không làm mất trạng thái mô phỏng.',72,638,1096,24,{size:17,bold:true,color:C.amber});
  note(s,['docs/01-UI-UX.md','src/OsSim.Wpf/MainWindow.xaml','src/OsSim.Wpf/ViewModels/MainWindowViewModel.cs']);
}

// 22. Module screens detail
{
  const s = pres.slides.add(); header(s, '3. Thiết kế, vùng kết quả', 'Mỗi mô-đun có visual riêng', 'Trạng thái phải có nhãn chữ. Màu sắc và animation chỉ hỗ trợ nhận biết.', 22, C.amber);
  const entries=[
    ['CPU','Gantt, CPU core, ready queue, process cards, metrics','P1 chạy, idle, context switch'],
    ['Đồng bộ','Actor, resource, buffer slots, wait graph, deadlock cycles','Ready, blocked, terminated'],
    ['Banker','Allocation/Max/Need, Work, safe sequence, RAG','Granted, WaitForResources, WouldBeUnsafe'],
    ['Bộ nhớ','Reference stream, address flow, frame RAM, page table, TLB, swap','TLB hit, page-table hit, page fault']
  ];
  const widths=[140,570,390];
  txt(s,'ui-map-h1','MÔ-ĐUN',72,220,widths[0],22,{size:15,bold:true,color:C.amber});
  txt(s,'ui-map-h2','KHU VỰC HIỂN THỊ',232,220,widths[1],22,{size:15,bold:true,color:C.amber});
  txt(s,'ui-map-h3','NHÃN TRẠNG THÁI',820,220,widths[2],22,{size:15,bold:true,color:C.amber});
  let y=256;
  for(let i=0;i<entries.length;i++){
    const [a,b,c]=entries[i];
    txt(s,`ui-map-a-${i}`,a,72,y+6,widths[0],30,{size:21,bold:true,color:[C.teal,C.amber,C.purple,C.coral][i]});
    txt(s,`ui-map-b-${i}`,b,232,y,560,58,{size:18,color:C.ink});
    txt(s,`ui-map-c-${i}`,c,820,y,348,58,{size:18,color:C.muted});
    if(i<entries.length-1) line(s,`ui-map-line-${i}`,72,y+68,1168,y+68,C.line,1);
    y+=90;
  }
  rect(s,'ui-map-note-bg',72,620,1096,36,C.tealLight,'none',0,5);
  txt(s,'ui-map-note','Giữ nhãn và giá trị rõ ràng khi Windows tắt animation. Không để màu là tín hiệu duy nhất.',86,627,1068,21,{size:16,bold:true,color:C.teal});
  note(s,['docs/01-UI-UX.md','src/OsSim.Wpf/Views/','src/OsSim.Wpf/Animations/']);
}

// 23. CPU policy detail
{
  const s = pres.slides.add(); header(s, '4. Cài đặt, Strategy', 'Các policy lập lịch CPU', 'CpuSchedulingModule dùng ICpuSchedulingPolicy để chọn tiến trình và quyết định ngắt.', 23, C.purple);
  const data=[
    ['FCFS','Đến trước chạy trước','Không ngắt'],
    ['SJF','Burst ngắn nhất trong ready queue','Không ngắt'],
    ['SRTF','Thời gian còn lại ngắn nhất','Ngắt khi ứng viên tốt hơn'],
    ['Priority','Số ưu tiên nhỏ hơn chạy trước','Có bản ngắt và không ngắt'],
    ['Round Robin','Mỗi lượt tối đa quantum','Queue FIFO; giữ thứ tự arrival']
  ];
  txt(s,'cpu-pol-h1','POLICY',72,220,170,22,{size:15,bold:true,color:C.purple});
  txt(s,'cpu-pol-h2','QUY TẮC CHỌN',260,220,500,22,{size:15,bold:true,color:C.purple});
  txt(s,'cpu-pol-h3','RÀNG BUỘC QUAN TRỌNG',798,220,370,22,{size:15,bold:true,color:C.purple});
  let y=254;
  for(let i=0;i<data.length;i++){
    const [a,b,c]=data[i];
    txt(s,`cpu-pol-a-${i}`,a,72,y+4,170,30,{size:20,bold:true,color:C.ink});
    txt(s,`cpu-pol-b-${i}`,b,260,y,500,42,{size:18,color:C.ink});
    txt(s,`cpu-pol-c-${i}`,c,798,y,370,44,{size:17,color:C.muted});
    if(i<data.length-1) line(s,`cpu-pol-line-${i}`,72,y+54,1168,y+54,C.line,1);
    y+=68;
  }
  rect(s,'cpu-tie-bg',72,612,1096,42,C.purpleLight,'none',0,5);
  txt(s,'cpu-tie','Hòa được giải quyết theo arrival time rồi thứ tự nhập. Arrival đúng biên quantum vào queue trước process vừa hết lượt.',86,620,1068,25,{size:16,bold:true,color:C.purple});
  note(s,['src/OsSim.Domain/Cpu/CpuSchedulingPolicies.cs','src/OsSim.Domain/Cpu/CpuSchedulingModule.cs','docs/00-BASELINE.md §4']);
}

// 24. Memory policy detail
{
  const s = pres.slides.add(); header(s, '4. Cài đặt, Strategy', 'Các policy thay trang và tác động', 'VirtualMemoryModule gọi IPageReplacementPolicy để chọn frame cần thay.', 24, C.purple);
  const data=[
    ['FIFO','Trang được nạp sớm nhất','Dựa vào LoadedOrder'],
    ['LRU','Trang lâu nhất chưa được dùng','Dựa vào LastAccessOrder'],
    ['Optimal','Lần dùng kế tiếp xa nhất','Cần biết chuỗi tương lai'],
    ['Clock','Quét vòng theo reference bit','Xóa bit 1 trước khi chọn victim']
  ];
  let y=226;
  for(let i=0;i<data.length;i++){
    const [a,b,c]=data[i];
    txt(s,`mem-pol-a-${i}`,a,78,y+5,150,30,{size:22,bold:true,color:[C.teal,C.blue,C.purple,C.coral][i]});
    txt(s,`mem-pol-b-${i}`,b,244,y,430,45,{size:19,color:C.ink});
    txt(s,`mem-pol-c-${i}`,c,698,y,460,45,{size:18,color:C.muted});
    if(i<data.length-1) line(s,`mem-pol-line-${i}`,78,y+57,1158,y+57,C.line,1);
    y+=78;
  }
  txt(s,'mem-replace-title','KHI THAY TRANG',78,556,260,25,{size:16,bold:true,color:C.coral});
  txt(s,'mem-replace-flow','Chọn victim, xóa mapping page table/TLB cũ, ghi swap-out, nạp trang mới, cập nhật frame và metrics.',78,588,1080,42,{size:19,color:C.ink});
  note(s,['src/OsSim.Domain/Memory/PageReplacementPolicies.cs','src/OsSim.Domain/Memory/VirtualMemoryModule.cs','docs/00-BASELINE.md §4']);
}

// 25. MVVM detail
{
  const s = pres.slides.add(); header(s, '4. Cài đặt, MVVM', 'Luồng dữ liệu và trách nhiệm lớp', 'View nhận binding. ViewModel điều phối input. Domain sở hữu luật và snapshot.', 25, C.purple);
  const flow=[
    ['View','Input, binding, lệnh'],['ViewModel','Parse, gọi Catalog, chiếu snapshot'],['Application','SimulationCatalog tạo session'],['Domain','Validate, step, policy, snapshot']
  ];
  const xs=[72,354,636,918];
  for(let i=0;i<flow.length;i++){
    const [a,b]=flow[i];
    node(s,`mvvm-d-${i}`,xs[i],254,250,122,a,b,[C.blue,C.teal,C.amber,C.purple][i],{titleSize:22,bodySize:17,bodyY:53});
    if(i<flow.length-1) line(s,`mvvm-d-link-${i}`,xs[i]+250,315,xs[i+1],315,C.soft,2);
  }
  node(s,'mvvm-playback-detail',354,425,532,102,'PlaybackController<T>','Timer và nút playback gọi ISimulationSession<TSnapshot>.\nTimer thuộc WPF, không thuộc Domain.',C.coral,{titleSize:21,bodySize:17,bodyY:49});
  line(s,'mvvm-playback-down',479,376,479,425,C.soft,2);
  txt(s,'mvvm-error-title','NHÁNH LỖI',72,564,210,24,{size:16,bold:true,color:C.coral});
  txt(s,'mvvm-error','Validate thất bại: ViewModel hiển thị lỗi có kiểu và giữ phiên đang mở. Request Banker chạy trên trạng thái giả định.',72,594,1094,44,{size:18,color:C.ink});
  note(s,['src/OsSim.Wpf/ViewModels/MainWindowViewModel.cs','src/OsSim.Wpf/Playback/PlaybackController.cs','src/OsSim.Application/SimulationCatalog.cs','docs/00-BASELINE.md §9']);
}

// 26. Test matrix detail
{
  const s = pres.slides.add(); header(s, '5. Kiểm thử, ma trận ca', 'Điều kiện vào và kết quả mong đợi', 'Checklist này mô tả điều cần kiểm. Nó không khẳng định lần chạy nào đã PASS.', 26, C.coral);
  const rows=[
    ['CPU','RR: arrival đúng biên quantum','Arrival vào ready queue trước process hết quantum; Gantt khớp thứ tự.'],
    ['Đồng bộ','Consumer chờ full semaphore','Producer phát signal; consumer đầu tiên được đánh thức theo FIFO.'],
    ['Đồng bộ','Dining Philosophers naive / ordering','Mode naive báo chu trình; resource ordering cho actor hoàn tất.'],
    ['Banker','Request kiểm tra trên bản sao','Granted, Wait hoặc WouldBeUnsafe; input session không đổi.'],
    ['Bộ nhớ','TLB eviction và page replacement','Page fault tách với page-table hit; mapping cũ bị xóa; swap metrics cập nhật.'],
    ['Session','Sai command hoặc branch sau rewind','Lỗi không sửa snapshot; transition hợp lệ mới bỏ nhánh tương lai cũ.']
  ];
  txt(s,'tm-h1','KHU VỰC',72,216,170,20,{size:14,bold:true,color:C.coral});
  txt(s,'tm-h2','CA',260,216,340,20,{size:14,bold:true,color:C.coral});
  txt(s,'tm-h3','EXPECTED',620,216,540,20,{size:14,bold:true,color:C.coral});
  let y=247;
  for(let i=0;i<rows.length;i++){
    const [a,b,c]=rows[i];
    txt(s,`tm-a-${i}`,a,72,y+3,170,28,{size:18,bold:true,color:[C.teal,C.amber,C.purple,C.coral,C.blue,C.teal][i]});
    txt(s,`tm-b-${i}`,b,260,y,340,46,{size:17,bold:true,color:C.ink});
    txt(s,`tm-c-${i}`,c,620,y,548,48,{size:17,color:C.muted});
    if(i<rows.length-1) line(s,`tm-line-${i}`,72,y+56,1168,y+56,C.line,1);
    y+=64;
  }
  rect(s,'tm-warning',72,644,1096,3,C.coral,'none',0);
  txt(s,'tm-warning-copy','Nguồn có 26 test case. Cần chạy suite và lưu log trước khi điền PASS vào checklist.',72,614,1096,24,{size:17,bold:true,color:C.coral});
  note(s,['tests/OsSim.Domain.Tests/','tests/OsSim.Application.Tests/','docs/00-BASELINE.md §§12']);
}

// 27. Checklist code map
{
  const s = pres.slides.add(); header(s, '6. Rà soát checklist, chi tiết', 'Trạng thái theo mã tiêu chí', 'Tổng hợp 20 mục của phiếu gốc. Điểm và hệ số cá nhân chưa được gán.', 27, C.blue);
  const blocks=[
    ['CÓ MINH CHỨNG','4.3','Kiến trúc phân tầng và hướng phụ thuộc có bằng chứng trong csproj và UML.',C.green,C.greenLight],
    ['MỘT PHẦN','1.1  1.2  1.4  2.1  2.2  2.4  3.2\n3.3  4.1  4.2  4.4  4.5  5.1','Có code hoặc tài liệu. Còn thiếu chạy thực tế, so sánh, phân công, đối chiếu UML hoặc ma trận kiểm thử.',C.blue,C.blueLight],
    ['CÒN THIẾU','1.3  2.3  4.6  5.2  5.3','Preset/benchmark, config/seed, đủ GoF, kiểm chứng liên mô-đun và fault-injection.',C.coral,C.coralLight],
    ['LỆCH PHẠM VI','3.1','Rubric yêu cầu phương trình và đơn vị SI. OsSim mô phỏng thuật toán OS rời rạc.',C.amber,C.amberLight]
  ];
  let y=222;
  for(let i=0;i<blocks.length;i++){
    const [label,ids,desc,color,light]=blocks[i];
    rect(s,`status-detail-bg-${i}`,72,y,1096,84,light,'none',0,7);
    txt(s,`status-detail-label-${i}`,label,92,y+12,190,24,{size:15,bold:true,color});
    txt(s,`status-detail-ids-${i}`,ids,292,y+10,355,58,{size:18,bold:true,color:C.ink});
    txt(s,`status-detail-desc-${i}`,desc,672,y+10,476,60,{size:17,color:C.ink});
    y+=96;
  }
  txt(s,'status-detail-caveat','“Có minh chứng” chỉ xác nhận tài liệu/mã trong repo. Lần rà soát này không chạy build, test, GUI hay demo.',72,618,1096,36,{size:17,bold:true,color:C.blue});
  note(s,['Checklist_BTL_KHTT_v2026.pdf, trang 1–3','docs/00-BASELINE.md','tests/']);
}

// 28. Detailed class map
{
  const s = pres.slides.add(); header(s, 'Phụ lục, phân tích UML', 'Lớp miền và quan hệ theo mô-đun', 'Bản đồ lớp bổ sung cho sơ đồ tổng quát: hợp đồng, input, snapshot và policy.', 28, C.blue);
  node(s,'detail-class-catalog',72,211,258,68,'SimulationCatalog','Tạo session theo mô-đun',C.blue,{titleSize:20,bodySize:15,bodyY:40});
  node(s,'detail-class-module-contract',390,211,454,68,'ISimulationModule<TInput, TSnapshot>','Validate(input)  |  CreateSession(input)',C.teal,{titleSize:19,bodySize:15,bodyY:40});
  node(s,'detail-class-session-contract',904,211,304,68,'ISimulationSession<TSnapshot>','StepForward  |  Backward  |  Reset',C.purple,{titleSize:15,bodySize:13,bodyY:43});
  line(s,'detail-catalog-module',330,245,390,245,C.soft,2);
  txt(s,'detail-catalog-module-label','điều phối',332,218,56,20,{size:12,color:C.muted,align:'center'});
  line(s,'detail-module-session',844,245,904,245,C.soft,2);
  txt(s,'detail-module-session-label','tạo phiên',846,218,56,20,{size:12,color:C.muted,align:'center'});
  line(s,'detail-class-trunk',617,279,617,301,C.soft,2);
  line(s,'detail-class-bus',199,301,1045,301,C.soft,2);
  const cols=[
    ['CpuSchedulingModule','CpuSchedulingInput\nCpuSimulationSnapshot\nICpuSchedulingPolicy\nFCFS / SJF / SRTF\nPriority / Round Robin',C.teal],
    ['SynchronizationModule','SynchronizationInput\nSynchronizationSnapshot\nVirtualActor / WaitForEdge\nReplayableSimulationSession<T>',C.amber],
    ['BankerModule','implements IBankerModule\nBankerInput / BankerProcessInput\nBankerSnapshot\nTestRequest(): BankerRequestResult',C.purple],
    ['VirtualMemoryModule','VirtualMemoryInput\nVirtualMemorySnapshot / MemoryMetrics\nIPageReplacementPolicy\nFIFO / LRU / Optimal / Clock',C.coral]
  ];
  const xs=[72,354,636,918];
  for(let i=0;i<cols.length;i++){
    const [title,body,color]=cols[i];
    line(s,`detail-class-drop-${i}`,xs[i]+127,301,xs[i]+127,326,C.soft,2);
    txt(s,`detail-class-realize-${i}`,'implements',xs[i]+70,305,116,18,{size:12,color:C.muted,align:'center'});
    node(s,`detail-class-module-${i}`,xs[i],326,254,242,title,body,color,{titleSize:18,bodySize:15,bodyY:52});
  }
  rect(s,'detail-class-note-bg',72,600,1096,48,C.blueLight,'none',0,5);
  txt(s,'detail-class-note','BankerModule triển khai interface chuyên biệt IBankerModule. CPU và bộ nhớ thay policy qua Strategy; các module tạo session với snapshot có kiểu.',88,609,1064,32,{size:16,bold:true,color:C.ink});
  note(s,['docs/uml/classes.puml','docs/00-BASELINE.md §§3–8','src/OsSim.Domain/']);
}

// 29. CPU worked example
{
  const s = pres.slides.add(); header(s, 'Phụ lục, lập lịch CPU', 'Truy vết Round Robin qua từng lát thời gian', 'Ví dụ minh họa: P1 đến lúc 0, CPU burst 3; P2 đến lúc 2, burst 2; quantum = 2.', 29, C.teal);
  const xs = [72, 353, 634, 915];
  const labels = [
    ['t = 0','P1 chạy','Còn 1 đơn vị'],
    ['t = 2','P2 đến','Vào ready queue'],
    ['t = 2','Đổi lượt','P1 vào cuối queue'],
    ['t = 5','Kết thúc','Cả hai hoàn tất']
  ];
  for(let i=0;i<labels.length;i++) node(s,`rr-step-${i}`,xs[i],222,246,82,labels[i][0],`${labels[i][1]} · ${labels[i][2]}`,[C.teal,C.blue,C.amber,C.purple][i],{titleSize:19,bodySize:15,bodyY:43});
  txt(s,'rr-gantt-label','GANTT',72,334,150,24,{size:16,bold:true,color:C.teal});
  rect(s,'rr-seg-p1a',140,372,400,66,C.teal,'none',0,4);
  rect(s,'rr-seg-p2',540,372,400,66,C.blue,'none',0,4);
  rect(s,'rr-seg-p1b',940,372,200,66,C.amber,'none',0,4);
  txt(s,'rr-seg-p1a-label','P1 · 0–2',140,389,400,30,{size:21,bold:true,color:C.white,align:'center'});
  txt(s,'rr-seg-p2-label','P2 · 2–4',540,389,400,30,{size:21,bold:true,color:C.white,align:'center'});
  txt(s,'rr-seg-p1b-label','P1 · 4–5',940,389,200,30,{size:19,bold:true,color:C.white,align:'center'});
  for(const [i,x] of [140,540,940,1140].entries()){
    line(s,`rr-tick-${i}`,x,442,x,454,C.ink,1);
    txt(s,`rr-time-${i}`,String([0,2,4,5][i]),x-18,458,38,22,{size:16,bold:true,color:C.muted,align:'center'});
  }
  rect(s,'rr-rule-bg',72,500,1096,94,C.tealLight,'none',0,6);
  txt(s,'rr-rule','Tại biên quantum, tiến trình đến đúng thời điểm được đưa vào ready queue trước khi tiến trình vừa hết lát CPU quay lại cuối hàng đợi.',92,516,1054,62,{size:20,bold:true,color:C.ink});
  note(s,['src/OsSim.Domain/Cpu/CpuSchedulingModule.cs','src/OsSim.Domain/Cpu/CpuSchedulingPolicies.cs','tests/OsSim.Domain.Tests/CpuSchedulingTests.cs']);
}

// 30. CPU metrics
{
  const s = pres.slides.add(); header(s, 'Phụ lục, lập lịch CPU', 'Đọc chỉ số từ Gantt chart', 'Cùng ví dụ Round Robin: completion time của P1 là 5, của P2 là 4.', 30, C.teal);
  rect(s,'cpu-formula-bg',72,218,1096,56,C.blueLight,'none',0,6);
  txt(s,'cpu-formula','Turnaround = Finish − Arrival     ·     Waiting = Turnaround − Burst     ·     Response = First start − Arrival',90,232,1060,30,{size:18,bold:true,color:C.ink});
  const cols=[72,160,270,380,540,665,790,935,1168];
  const heads=['PID','Arrival','Burst','First start','Finish','Turnaround','Waiting','Response'];
  const widths=cols.slice(0,-1).map((x,i)=>cols[i+1]-x);
  for(let i=0;i<heads.length;i++) txt(s,`cpu-metric-head-${i}`,heads[i],cols[i]+4,300,widths[i]-8,42,{size:15,bold:true,color:C.blue,align:i===0?'left':'center'});
  const rows=[['P1','0','3','0','5','5','2','0'],['P2','2','2','2','4','2','0','0']];
  for(let r=0;r<rows.length;r++){
    const y=346+r*64; rect(s,`cpu-metric-row-${r}`,72,y,1096,52,r%2?C.paper:C.pale,C.line,0.8,4);
    for(let c=0;c<rows[r].length;c++) txt(s,`cpu-metric-${r}-${c}`,rows[r][c],cols[c]+4,y+12,widths[c]-8,28,{size:19,bold:c===0,color:c===0?[C.teal,C.blue][r]:C.ink,align:c===0?'left':'center'});
  }
  rect(s,'cpu-average-bg',72,505,1096,76,C.tealLight,'none',0,6);
  txt(s,'cpu-average','Trung bình: waiting = 1 đơn vị  ·  turnaround = 3,5 đơn vị  ·  response = 0',92,526,1050,34,{size:21,bold:true,color:C.teal});
  txt(s,'cpu-metric-note','Chỉ số là kết quả của bộ dữ liệu minh họa; thay arrival, burst hoặc quantum sẽ làm kết quả thay đổi.',72,610,1096,28,{size:16,color:C.muted});
  note(s,['src/OsSim.Domain/Cpu/CpuModels.cs','src/OsSim.Domain/Cpu/CpuSchedulingModule.cs']);
}

// 31. Producer-consumer trace
{
  const s = pres.slides.add(); header(s, 'Phụ lục, đồng bộ', 'Producer / Consumer: trạng thái buffer', 'Buffer có capacity = 2; theo dõi occupancy khi producer và consumer thay phiên.', 31, C.amber);
  const steps=[
    ['Bắt đầu','[]','0'],['Produce A','[A]','1'],['Produce B','[A,B]','2'],['Consume A','[B]','1'],['Produce C','[B,C]','2'],['Consume B','[C]','1'],['Consume C','[]','0']
  ];
  const start=72,w=140,g=17;
  for(let i=0;i<steps.length;i++){
    const [action,buf,count]=steps[i],x=start+i*(w+g);
    node(s,`pc-step-${i}`,x,276,w,118,action,`Buffer ${buf}\nOccupancy ${count}/2`,i===2||i===4?C.coral:[C.teal,C.blue,C.amber,C.purple][i%4],{titleSize:16,bodySize:15,bodyY:48});
    if(i<steps.length-1) txt(s,`pc-arrow-${i}`,'→',x+w+1,321,g-1,24,{size:20,bold:true,color:C.muted,align:'center'});
  }
  rect(s,'pc-invariant-bg',72,442,1096,78,C.amberLight,'none',0,6);
  txt(s,'pc-invariant','Invariant: 0 ≤ occupancy ≤ capacity. Producer chờ khi đầy; consumer chờ khi rỗng. Semaphore đánh thức actor đang đợi theo hàng chờ.',92,460,1050,48,{size:19,bold:true,color:C.ink});
  txt(s,'pc-learning','Quan sát snapshot giúp phân biệt actor Ready, Blocked và bước vừa tạo hoặc tiêu thụ sản phẩm.',72,551,1096,34,{size:18,color:C.muted});
  note(s,['src/OsSim.Domain/Synchronization/SynchronizationModule.cs','src/OsSim.Domain/Synchronization/SynchronizationModels.cs','tests/OsSim.Domain.Tests/SynchronizationTests.cs']);
}

// 32. Dining philosophers
{
  const s = pres.slides.add(); header(s, 'Phụ lục, đồng bộ', 'Dining Philosophers: nhận diện và phá deadlock', 'Hai chế độ minh họa tác động của thứ tự lấy tài nguyên.', 32, C.amber);
  rect(s,'dining-naive',72,230,520,310,C.coralLight,'none',0,8);
  txt(s,'dining-naive-title','NAIVE · LẤY NĨA TRÁI TRƯỚC',96,252,460,32,{size:18,bold:true,color:C.coral});
  txt(s,'dining-cycle','P0 giữ F0, chờ F1  →  P1 giữ F1, chờ F2\nP2 giữ F2, chờ F3  →  P3 giữ F3, chờ F0',96,311,462,100,{size:20,bold:true,color:C.ink,lineSpacing:1.25});
  rect(s,'dining-cycle-tag',96,448,462,55,C.white,'none',0,5);
  txt(s,'dining-cycle-label','Wait-for graph có chu trình → có thể deadlock',110,462,430,28,{size:16,bold:true,color:C.coral});
  rect(s,'dining-order',640,230,528,310,C.tealLight,'none',0,8);
  txt(s,'dining-order-title','RESOURCE ORDERING',664,252,470,32,{size:18,bold:true,color:C.teal});
  txt(s,'dining-order-body','1. Gắn thứ tự cố định cho các nĩa.\n2. Mỗi triết gia lấy nĩa có ID nhỏ trước.\n3. Ăn xong thì nhả cả hai tài nguyên.',664,307,470,124,{size:20,color:C.ink,lineSpacing:1.2});
  rect(s,'dining-order-tag',664,448,470,55,C.white,'none',0,5);
  txt(s,'dining-order-label','Thứ tự chung loại bỏ cạnh chờ ngược vòng',680,462,438,28,{size:16,bold:true,color:C.teal});
  txt(s,'dining-condition','Mục tiêu quan sát: trạng thái actor, tài nguyên đang giữ, hàng chờ và chu trình trong wait graph.',72,574,1096,38,{size:18,color:C.muted});
  note(s,['src/OsSim.Domain/Synchronization/SynchronizationModule.cs','tests/OsSim.Domain.Tests/SynchronizationTests.cs']);
}

// 33. Banker safe sequence
{
  const s = pres.slides.add(); header(s, 'Phụ lục, Banker', 'Banker: lần theo safe sequence', 'Ví dụ kinh điển với Available = (3,3,2); Need = Max − Allocation.', 33, C.purple);
  const widths=[88,140,190,235,443], starts=[72,160,300,490,725];
  const heads=['Bước','Process','Need','Work trước','Work sau khi trả tài nguyên'];
  for(let i=0;i<heads.length;i++) txt(s,`banker-safe-head-${i}`,heads[i],starts[i]+4,252,widths[i]-8,42,{size:15,bold:true,color:C.purple,align:i===0?'left':'center'});
  const rows=[
    ['0','—','—','(3,3,2)','(3,3,2)'],
    ['1','P1','(1,2,2)','(3,3,2)','(5,3,2)'],
    ['2','P3','(0,1,1)','(5,3,2)','(7,4,3)'],
    ['3','P4','(4,3,1)','(7,4,3)','(7,4,5)'],
    ['4','P0','(7,4,3)','(7,4,5)','(7,5,5)'],
    ['5','P2','(6,0,0)','(7,5,5)','(10,5,7)']
  ];
  for(let r=0;r<rows.length;r++){
    const y=298+r*47; rect(s,`banker-safe-row-${r}`,72,y,1096,40,r%2?C.paper:C.pale,C.line,0.7,3);
    for(let c=0;c<rows[r].length;c++) txt(s,`banker-safe-${r}-${c}`,rows[r][c],starts[c]+4,y+9,widths[c]-8,23,{size:16,bold:c===1,color:c===1?C.purple:C.ink,align:c===0?'left':'center'});
  }
  rect(s,'banker-sequence-bg',72,594,1096,45,C.purpleLight,'none',0,5);
  txt(s,'banker-sequence','Safe sequence: P1 → P3 → P4 → P0 → P2. Mỗi bước chỉ hoàn tất khi Need ≤ Work.',90,605,1060,24,{size:18,bold:true,color:C.purple});
  note(s,['docs/00-BASELINE.md §4','src/OsSim.Domain/ResourceAllocation/BankerModule.cs','tests/OsSim.Domain.Tests/']);
}

// 34. Banker request
{
  const s = pres.slides.add(); header(s, 'Phụ lục, Banker', 'Banker: kiểm tra request trên bản sao', 'Mô phỏng yêu cầu tài nguyên không làm thay đổi session gốc khi bị từ chối.', 34, C.purple);
  const cards=[
    ['1 · Kiểm tra miền','Request không âm, số chiều khớp và Request ≤ Need.'],
    ['2 · Kiểm tra khả dụng','Nếu Request > Available, tiến trình phải chờ.'],
    ['3 · Tạo trạng thái thử','Trừ Available; cộng Allocation; trừ Need trên bản sao.'],
    ['4 · Chạy kiểm tra an toàn','Safe → cấp; unsafe → từ chối trạng thái thử.']
  ];
  const xs=[72,353,634,915];
  for(let i=0;i<cards.length;i++) node(s,`request-step-${i}`,xs[i],245,246,138,cards[i][0],cards[i][1],[C.blue,C.amber,C.teal,C.purple][i],{titleSize:17,bodySize:16,bodyY:51});
  const resultCards=[
    ['GRANTED','Request được cấp trên session đã xác nhận.',C.green,C.greenLight],
    ['WAIT','Tài nguyên chưa đủ; trạng thái gốc giữ nguyên.',C.amber,C.amberLight],
    ['WOULD BE UNSAFE','Cấp thử làm mất điều kiện an toàn; không commit.',C.coral,C.coralLight]
  ];
  for(let i=0;i<resultCards.length;i++){
    const [title,body,color,light]=resultCards[i],x=72+i*372;
    rect(s,`request-result-bg-${i}`,x,430,344,120,light,'none',0,7);
    txt(s,`request-result-title-${i}`,title,x+18,448,308,26,{size:16,bold:true,color});
    txt(s,`request-result-body-${i}`,body,x+18,482,308,54,{size:16,color:C.ink});
  }
  txt(s,'request-note','Các nhánh kết quả cần được đối chiếu bằng test. Checklist hiện chưa đánh dấu ca Banker là PASS.',72,584,1096,34,{size:17,bold:true,color:C.muted});
  note(s,['src/OsSim.Domain/ResourceAllocation/BankerModule.cs','src/OsSim.Domain/ResourceAllocation/IBankerModule.cs','docs/00-BASELINE.md §4']);
}

// 35. Virtual address translation
{
  const s = pres.slides.add(); header(s, 'Phụ lục, bộ nhớ ảo', 'Dịch địa chỉ ảo thành VPN và offset', 'Ví dụ 16-bit: VA = 0x1234; page size = 1024 byte.', 35, C.coral);
  rect(s,'va-bits-bg',72,222,1096,76,C.blueLight,'none',0,6);
  txt(s,'va-bits','4660 = 4 × 1024 + 564     →     VPN = floor(4660 / 1024) = 4     ·     Offset = 564',92,244,1054,32,{size:22,bold:true,color:C.ink,align:'center'});
  node(s,'va-vpn',72,348,306,112,'VIRTUAL PAGE','VPN 4',C.blue,{titleSize:16,bodySize:29,bodyY:53,bodyColor:C.ink});
  node(s,'va-offset',430,348,306,112,'PAGE OFFSET','564 bytes',C.teal,{titleSize:16,bodySize:29,bodyY:53,bodyColor:C.ink});
  node(s,'va-pfn',788,348,380,112,'EXAMPLE PAGE TABLE ENTRY','Nếu PTE[4] → frame 7',C.purple,{titleSize:15,bodySize:21,bodyY:51,bodyColor:C.ink});
  txt(s,'va-plus','+',380,389,50,35,{size:28,bold:true,color:C.muted,align:'center'});
  txt(s,'va-arrow','→',736,389,52,35,{size:25,bold:true,color:C.muted,align:'center'});
  rect(s,'va-pa-bg',72,506,1096,72,C.coralLight,'none',0,6);
  txt(s,'va-pa','Physical address minh họa = 7 × 1024 + 564 = 7732 (0x1E34)',92,526,1054,30,{size:21,bold:true,color:C.coral,align:'center'});
  txt(s,'va-note','Mapping frame 7 chỉ dùng để minh họa phép ghép; kết quả thực tế do page table của phiên mô phỏng quyết định.',72,602,1096,32,{size:16,color:C.muted});
  note(s,['src/OsSim.Domain/Memory/VirtualMemoryModule.cs','src/OsSim.Domain/Memory/VirtualMemoryModels.cs','tests/OsSim.Domain.Tests/VirtualMemoryTests.cs']);
}

// 36. Replacement trace
{
  const s = pres.slides.add(); header(s, 'Phụ lục, bộ nhớ ảo', 'Thay trang: cùng chuỗi, khác nạn nhân', 'Chuỗi tham chiếu trong test: 7, 0, 1, 2, 0, 3, 0, 4, 2, 3, 0, 3, 2; RAM có 3 frame.', 36, C.coral);
  const refs=[7,0,1,2,0,3,0,4,2,3,0,3,2],start=72,w=70,g=13;
  for(let i=0;i<refs.length;i++){
    const x=start+i*(w+g); rect(s,`ref-chip-${i}`,x,232,w,54,i===0?C.coralLight:C.paper,C.line,1,5);
    txt(s,`ref-chip-value-${i}`,String(refs[i]),x,246,w,28,{size:20,bold:true,color:C.ink,align:'center'});
  }
  txt(s,'ref-stream-label','THAM CHIẾU TRANG',72,302,300,22,{size:14,bold:true,color:C.coral});
  const rows=[
    ['FIFO','Đuổi trang nạp sớm nhất','10 lỗi trang',C.blue],
    ['LRU','Đuổi trang lâu nhất chưa dùng','9 lỗi trang',C.teal],
    ['Optimal','Đuổi trang được dùng xa nhất trong tương lai','7 lỗi trang',C.purple],
    ['Clock','Quét theo reference bit và clock hand','Dựa trên trạng thái bit',C.amber]
  ];
  for(let i=0;i<rows.length;i++){
    const [name,rule,count,color]=rows[i],y=342+i*59;
    rect(s,`replace-row-${i}`,72,y,1096,48,i%2?C.paper:C.pale,C.line,0.7,4);
    txt(s,`replace-name-${i}`,name,90,y+11,180,25,{size:17,bold:true,color});
    txt(s,`replace-rule-${i}`,rule,290,y+11,600,25,{size:16,color:C.ink});
    txt(s,`replace-count-${i}`,count,905,y+11,240,25,{size:16,bold:true,color,align:'right'});
  }
  txt(s,'replace-note','Số FIFO = 10 và Optimal = 7 là kỳ vọng được khai báo trong test nguồn; lượt rà soát này chưa chạy test. LRU = 9 tính theo cùng trace.',72,592,1096,42,{size:15,bold:true,color:C.muted});
  note(s,['src/OsSim.Domain/Memory/PageReplacementPolicies.cs','tests/OsSim.Domain.Tests/VirtualMemoryTests.cs']);
}

// 37. TLB and page-fault flow
{
  const s = pres.slides.add(); header(s, 'Phụ lục, bộ nhớ ảo', 'TLB miss không đồng nghĩa với page fault', 'Tách riêng tra cứu TLB, tra page table và lỗi trang để đọc đúng metrics.', 37, C.coral);
  const branches=[
    ['TLB HIT','Lấy frame từ TLB\nDịch địa chỉ ngay',C.teal,C.tealLight],
    ['TLB MISS · PTE PRESENT','Đọc page table\nNạp mapping vào TLB',C.blue,C.blueLight],
    ['TLB MISS · PTE ABSENT','Page fault\nNạp trang, cập nhật mapping',C.coral,C.coralLight]
  ];
  for(let i=0;i<branches.length;i++){
    const [title,body,color,light]=branches[i],x=72+i*372;
    rect(s,`tlb-branch-${i}`,x,260,344,142,light,'none',0,7);
    txt(s,`tlb-title-${i}`,title,x+18,281,308,25,{size:16,bold:true,color});
    txt(s,`tlb-body-${i}`,body,x+18,325,308,56,{size:18,color:C.ink,lineSpacing:1.2});
  }
  txt(s,'tlb-separators','TLB lookup → page table lookup → nếu mapping vắng mặt thì xử lý page fault',72,431,1096,30,{size:18,bold:true,color:C.ink,align:'center'});
  const metrics=[['TLB hits','mapping được tìm thấy trong TLB'],['TLB misses','cần tra page table'],['Page-table hits','PTE hợp lệ dù TLB miss'],['Page faults','trang chưa resident trong RAM']];
  for(let i=0;i<metrics.length;i++){
    const x=72+i*276; txt(s,`tlb-metric-${i}`,metrics[i][0],x,500,258,25,{size:16,bold:true,color:[C.teal,C.blue,C.purple,C.coral][i]});
    txt(s,`tlb-metric-desc-${i}`,metrics[i][1],x,532,258,54,{size:15,color:C.muted});
  }
  note(s,['src/OsSim.Domain/Memory/VirtualMemoryModule.cs','tests/OsSim.Domain.Tests/VirtualMemoryTests.cs']);
}

// 38. Session history
{
  const s = pres.slides.add(); header(s, 'Phụ lục, hợp đồng session', 'Tiến, lùi và tạo nhánh trạng thái', 'Snapshot cho phép quan sát từng bước mà không phụ thuộc timer giao diện.', 38, C.blue);
  rect(s,'timeline-bg',72,228,520,314,C.blueLight,'none',0,8);
  txt(s,'timeline-title','TIMELINE · TRACE HỮU HẠN',96,250,470,28,{size:17,bold:true,color:C.blue});
  const timeline=['S0','S1','S2','S3'];
  for(let i=0;i<timeline.length;i++){
    const x=100+i*112; rect(s,`timeline-node-${i}`,x,328,76,58,i===2?C.blue:C.white,C.line,1,5);
    txt(s,`timeline-node-label-${i}`,timeline[i],x,343,76,26,{size:18,bold:true,color:i===2?C.white:C.ink,align:'center'});
    if(i<timeline.length-1) txt(s,`timeline-arrow-${i}`,'→',x+78,344,34,24,{size:19,bold:true,color:C.blue,align:'center'});
  }
  txt(s,'timeline-rule','Back: S2 → S1       Forward: S1 → S2       Reset: bất kỳ bước → S0',96,421,472,50,{size:17,bold:true,color:C.ink,align:'center'});
  txt(s,'timeline-kind','Số bước có thể biết trước.',96,493,472,26,{size:15,color:C.muted,align:'center'});
  rect(s,'replay-bg',640,228,528,314,C.amberLight,'none',0,8);
  txt(s,'replay-title','REPLAYABLE · TRACE THEO ACTOR',664,250,480,28,{size:17,bold:true,color:C.amber});
  txt(s,'replay-steps','S0 → Producer → S1 → Consumer → S2',664,330,480,34,{size:19,bold:true,color:C.ink,align:'center'});
  txt(s,'replay-branch','Lùi về S1 rồi chọn actor khác:\nchỉ transition thành công mới thay lịch sử tương lai.',674,396,460,76,{size:17,color:C.ink,align:'center',lineSpacing:1.2});
  txt(s,'replay-kind','Số bước tương lai chưa biết trước; lỗi lệnh không đổi snapshot.',664,493,480,34,{size:15,color:C.muted,align:'center'});
  note(s,['src/OsSim.Domain/Simulation/SimulationContracts.cs','src/OsSim.Domain/Simulation/TimelineSimulationSession.cs','src/OsSim.Domain/Simulation/ReplayableSimulationSession.cs']);
}

// 39. Presentation flow
{
  const s = pres.slides.add(); header(s, 'Gợi ý thuyết trình', 'Kịch bản trình bày 4 phút', 'Lời dẫn tham khảo; cần chạy demo và xác nhận kết quả trên máy trình bày trước khi bảo vệ.', 39, C.teal);
  const agenda=[
    ['00:00–00:30','Nêu mục tiêu','Bốn mô-đun, phạm vi mô phỏng và kiến trúc phân lớp.',C.blue],
    ['00:30–01:20','Chạy CPU','Nhập P1/P2; theo dõi Gantt, ready queue và chỉ số.',C.teal],
    ['01:20–02:00','Đồng bộ','Thực hiện actor; quan sát buffer, Blocked/Ready và wait graph.',C.amber],
    ['02:00–03:10','Banker + bộ nhớ','Kiểm tra request an toàn; dịch VA, TLB và thay trang.',C.purple],
    ['03:10–04:00','Kết luận','Trình bày checklist, phần còn thiếu và bước hoàn thiện tiếp theo.',C.coral]
  ];
  let y=221;
  for(let i=0;i<agenda.length;i++){
    const [time,title,body,color]=agenda[i];
    rect(s,`defense-row-${i}`,72,y,1096,68,i%2?C.paper:C.pale,C.line,0.8,5);
    rect(s,`defense-accent-${i}`,72,y,6,68,color,'none',0);
    txt(s,`defense-time-${i}`,time,92,y+20,150,26,{size:16,bold:true,color});
    txt(s,`defense-title-${i}`,title,256,y+18,210,28,{size:19,bold:true,color:C.ink});
    txt(s,`defense-body-${i}`,body,480,y+16,666,38,{size:16,color:C.muted});
    y+=78;
  }
  rect(s,'defense-note-bg',72,625,1096,30,C.amberLight,'none',0,4);
  txt(s,'defense-note','Thời lượng là gợi ý. Không trình bày test hoặc demo là đã PASS nếu chưa chạy và lưu bằng chứng.',84,629,1070,22,{size:14,bold:true,color:C.ink});
  note(s,['README.md','docs/00-BASELINE.md','Checklist_BTL_KHTT_v2026.pdf']);
}

// 40. Close
{
  const s = pres.slides.add(); s.background.fill = C.deep;
  txt(s, 'close-label', 'KẾT LUẬN', 74, 78, 320, 30, { size: 17, bold: true, color: '#92D4C9' });
  txt(s, 'close-title', 'Người học theo dõi\ntừng quyết định của thuật toán', 74, 132, 950, 142, { size: 48, bold: true, color: C.white, lineSpacing: 0.98 });
  txt(s, 'close-body', 'OsSim đã có bốn mô-đun, hợp đồng session dùng chung, hai kiểu session, UI WPF và test theo từng miền.\n\nLần đánh giá này ghi nhận bằng chứng trong repo. Kết quả chạy, khảo sát người học và minh chứng làm việc nhóm cần được xác nhận riêng.', 78, 330, 985, 154, { size: 23, color: '#D8E0EB', lineSpacing: 1.18 });
  line(s, 'close-rule', 78, 546, 1125, 546, '#3A4960', 1);
  txt(s, 'close-end', 'OS SIMULATION STUDIO     MI4090', 78, 577, 720, 28, { size: 18, bold: true, color: '#92D4C9' });
  txt(s, 'close-page', '40', 1160, 630, 50, 26, { size: 16, color: '#91A0B5', align: 'right' });
  note(s, ['README.md', 'docs/00-BASELINE.md', 'tests/']);
}

const candidatePath = path.join(BUILD, 'candidate.pptx');
await fs.mkdir(BUILD, { recursive: true });
const draft = await PresentationFile.exportPptx(pres);
await draft.save(candidatePath);
const { finalizePresentation } = await import(pathToFileURL(path.join(SKILL_DIR, 'container_tools/artifact_tool_utils.mjs')).href);
await fs.rm(FINAL_PPTX, { force: true });
const result = await finalizePresentation({
  explicitTotalSlideCount: pres.slides.items.length,
  workspaceDir: ROOT,
  candidatePath,
  finalPath: FINAL_PPTX,
  pythonExecutable: RUNTIME_PYTHON,
  integrityValidatorPath: path.join(SKILL_DIR, 'container_tools/inspect_presentation_package_integrity.py'),
  layoutValidatorPath: path.join(SKILL_DIR, 'container_tools/inspect_presentation_layout_geometry.py'),
  layoutArgs: ['--expected-slide-size-emu', '12192000,6858000', '--validate-bullet-geometry', '--validate-heading-fit'],
  requiredNativeTableOwnerSlides: [],
  fontPolicy: { basis: 'design', families: [FONT] },
  // This runtime's Artifact Tool PPTX importer times out in its WASM fallback.
  // Package/layout checks and a LibreOffice open/render provide the local verification.
  verifyArtifactToolImport: false,
  receiptPath: path.join(BUILD, 'validation.json')
});
console.log(JSON.stringify({ finalPath: FINAL_PPTX, slides: pres.slides.items.length, finalizer: result }, null, 2));
