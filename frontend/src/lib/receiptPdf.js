import { formatDateTime, formatTaka } from './format.js';

// Payment receipt PDF, generated in the browser (no library, no server call).
// The receipt is drawn on a canvas (so any text, including Bangla names and the taka sign, renders
// correctly) and embedded as one JPEG image in a minimal single-page PDF (A5 portrait).

const PAGE_W = 420; // PDF points (A5)
const PAGE_H = 595;
const SCALE = 3; // canvas pixels per point
const FONT = "Inter, 'Segoe UI', system-ui, Roboto, 'Noto Sans Bengali', 'Nirmala UI', sans-serif";

function fit(ctx, text, maxWidth) {
  let t = String(text ?? '—');
  if (ctx.measureText(t).width <= maxWidth) return t;
  while (t.length > 1 && ctx.measureText(`${t}…`).width > maxWidth) t = t.slice(0, -1);
  return `${t}…`;
}

function drawReceipt({ payment: p, student: s }) {
  const canvas = document.createElement('canvas');
  canvas.width = PAGE_W * SCALE;
  canvas.height = PAGE_H * SCALE;
  const ctx = canvas.getContext('2d');
  ctx.scale(SCALE, SCALE);

  ctx.fillStyle = '#ffffff';
  ctx.fillRect(0, 0, PAGE_W, PAGE_H);

  // header band
  ctx.fillStyle = '#173b67';
  ctx.fillRect(0, 0, PAGE_W, 84);
  ctx.fillStyle = '#14b8a6';
  ctx.fillRect(0, 84, PAGE_W, 4);
  ctx.fillStyle = '#ffffff';
  ctx.font = `700 20px ${FONT}`;
  ctx.fillText('Student Fee and Due Ledger', 32, 38);
  ctx.font = `500 13px ${FONT}`;
  ctx.fillStyle = '#d6e2f1';
  ctx.fillText('Payment receipt', 32, 60);

  // receipt number
  ctx.fillStyle = '#64748b';
  ctx.font = `600 11px ${FONT}`;
  ctx.fillText('RECEIPT NO.', 32, 128);
  ctx.fillStyle = '#1e293b';
  ctx.font = `700 28px ${FONT}`;
  ctx.fillText(String(p.receiptNo), 32, 160);

  // amount
  ctx.fillStyle = '#64748b';
  ctx.font = `600 11px ${FONT}`;
  ctx.fillText('AMOUNT RECEIVED', 32, 204);
  ctx.fillStyle = '#15803d';
  ctx.font = `700 34px ${FONT}`;
  ctx.fillText(formatTaka(p.amount), 32, 240);

  // details
  const rows = [
    ['Student', s.name],
    ['Mobile', s.mobile],
    ['Program', s.programName],
    ['Branch', p.branchName],
    ['Received at', formatDateTime(p.receivedAt)],
  ];
  let y = 290;
  for (const [label, value] of rows) {
    ctx.strokeStyle = '#e2e8f0';
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.moveTo(32, y - 20);
    ctx.lineTo(PAGE_W - 32, y - 20);
    ctx.stroke();
    ctx.fillStyle = '#64748b';
    ctx.font = `500 12px ${FONT}`;
    ctx.fillText(label, 32, y);
    ctx.fillStyle = '#1e293b';
    ctx.font = `600 13px ${FONT}`;
    ctx.textAlign = 'right';
    ctx.fillText(fit(ctx, value, 250), PAGE_W - 32, y);
    ctx.textAlign = 'left';
    y += 38;
  }
  ctx.strokeStyle = '#e2e8f0';
  ctx.beginPath();
  ctx.moveTo(32, y - 20);
  ctx.lineTo(PAGE_W - 32, y - 20);
  ctx.stroke();

  // reversed notice
  if (p.reversedAt) {
    y += 8;
    ctx.fillStyle = '#fdecec';
    ctx.fillRect(32, y - 18, PAGE_W - 64, 66);
    ctx.fillStyle = '#dc2626';
    ctx.fillRect(32, y - 18, 4, 66);
    ctx.font = `700 13px ${FONT}`;
    ctx.fillText('THIS PAYMENT WAS REVERSED', 48, y + 2);
    ctx.fillStyle = '#7f1d1d';
    ctx.font = `500 11px ${FONT}`;
    ctx.fillText(fit(ctx, formatDateTime(p.reversedAt), PAGE_W - 100), 48, y + 20);
    ctx.fillText(fit(ctx, `Reason: ${p.reversalReason ?? ''}`, PAGE_W - 100), 48, y + 36);
  }

  // footer
  ctx.fillStyle = '#94a3b8';
  ctx.font = `500 10px ${FONT}`;
  ctx.fillText(`Generated on ${formatDateTime(new Date())} (Bangladesh time)`, 32, PAGE_H - 28);

  return canvas;
}

function canvasToJpeg(canvas) {
  const dataUrl = canvas.toDataURL('image/jpeg', 0.92);
  const bin = atob(dataUrl.split(',')[1]);
  const bytes = new Uint8Array(bin.length);
  for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
  return bytes;
}

function buildPdf(jpeg, width, height) {
  const enc = new TextEncoder();
  const chunks = [];
  const offsets = [];
  let length = 0;
  const push = (data) => {
    const b = typeof data === 'string' ? enc.encode(data) : data;
    chunks.push(b);
    length += b.length;
  };
  const obj = (n, body) => {
    offsets[n] = length;
    push(`${n} 0 obj\n`);
    push(body);
    push('\nendobj\n');
  };

  push('%PDF-1.4\n');
  obj(1, '<< /Type /Catalog /Pages 2 0 R >>');
  obj(2, '<< /Type /Pages /Kids [3 0 R] /Count 1 >>');
  obj(
    3,
    `<< /Type /Page /Parent 2 0 R /MediaBox [0 0 ${PAGE_W} ${PAGE_H}] /Resources << /XObject << /Im0 4 0 R >> >> /Contents 5 0 R >>`
  );
  offsets[4] = length;
  push(`4 0 obj\n<< /Type /XObject /Subtype /Image /Width ${width} /Height ${height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length ${jpeg.length} >>\nstream\n`);
  push(jpeg);
  push('\nendstream\nendobj\n');
  const content = `q ${PAGE_W} 0 0 ${PAGE_H} 0 0 cm /Im0 Do Q`;
  obj(5, `<< /Length ${content.length} >>\nstream\n${content}\nendstream`);

  const xref = length;
  push(`xref\n0 6\n0000000000 65535 f \n`);
  for (let n = 1; n <= 5; n++) push(`${String(offsets[n]).padStart(10, '0')} 00000 n \n`);
  push(`trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF`);

  const out = new Uint8Array(length);
  let pos = 0;
  for (const c of chunks) {
    out.set(c, pos);
    pos += c.length;
  }
  return out;
}

export function downloadReceiptPdf({ payment, student }) {
  const canvas = drawReceipt({ payment, student });
  const pdf = buildPdf(canvasToJpeg(canvas), canvas.width, canvas.height);
  const url = URL.createObjectURL(new Blob([pdf], { type: 'application/pdf' }));
  const a = document.createElement('a');
  a.href = url;
  a.download = `receipt-${payment.receiptNo}.pdf`;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 2000);
}
