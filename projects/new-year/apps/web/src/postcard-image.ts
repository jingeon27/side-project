import type { TCard } from './card';

const width = 1080;
const inset = 78;
const textWidth = width - inset * 2;
const lineHeight = 70;
const nameHeight = 86;
const ink = '#342c27';
const labelFont = 'italic 51px "Apple Chancery", Georgia, serif';
const bodyFont = '44px "New Year Batang", "Nanum Myeongjo", AppleMyungjo, "Noto Serif CJK KR", serif';

function wrapParagraph(context: CanvasRenderingContext2D, paragraph: string) {
  const lines = [''];
  for (const part of paragraph.match(/\s*\S+/gu) ?? []) {
    const line = lines.at(-1) ?? '';
    if (context.measureText(line + part).width <= textWidth) {
      lines[lines.length - 1] = line + part;
      continue;
    }

    // Move whole words first, then split long unspaced text only between graphemes.
    if (line) lines.push('');
    for (const { segment } of new Intl.Segmenter('ko').segment(part.trimStart())) {
      const current = lines.at(-1) ?? '';
      if (current && context.measureText(current + segment).width > textWidth) {
        lines.push(segment);
        continue;
      }
      lines[lines.length - 1] = current + segment;
    }
  }
  return lines;
}

function drawDivider(context: CanvasRenderingContext2D, y: number) {
  const center = width / 2;
  context.fillStyle = '#d6b985';
  context.fillRect(inset, y - 1, center - inset - 36, 2);
  context.fillRect(center + 36, y - 1, center - inset - 36, 2);
  context.fillStyle = '#bd8e49';
  context.beginPath();
  context.moveTo(center, y - 20);
  context.quadraticCurveTo(center + 3, y - 3, center + 17, y);
  context.quadraticCurveTo(center + 3, y + 3, center, y + 20);
  context.quadraticCurveTo(center - 3, y + 3, center - 17, y);
  context.quadraticCurveTo(center - 3, y - 3, center, y - 20);
  context.fill();
}

function drawName(context: CanvasRenderingContext2D, label: 'To.' | 'From.', name: string, y: number) {
  context.font = labelFont;
  const offset = context.measureText(label).width + 20;
  context.font = bodyFont;
  const nameWidth = Math.min(context.measureText(name).width, textWidth - offset);
  const x = label === 'To.' ? inset : width - inset - nameWidth - offset;
  context.fillStyle = ink;
  context.fillText(name, x + offset, y, textWidth - offset);
  context.fillStyle = '#b53c2f';
  context.font = labelFont;
  context.fillText(label, x, y);
}

export async function createNewYearImage(card: TCard): Promise<Blob> {
  const cover = new Image();
  cover.src = `/images/new-year/${card.design}.webp`;
  await Promise.all([
    cover.decode(),
    document.fonts.load(bodyFont, card.recipient + card.message + card.sender),
  ]);

  const canvas = document.createElement('canvas');
  canvas.width = width;
  const context = canvas.getContext('2d');
  if (!context) throw new Error('Canvas unavailable');

  context.font = bodyFont;
  const lines = card.message.split('\n').flatMap((paragraph) => wrapParagraph(context, paragraph));
  const coverHeight = Math.round((width * cover.naturalHeight) / cover.naturalWidth);
  const firstRow = coverHeight + 154;
  const messageTop = firstRow + (card.recipient ? nameHeight : 0);
  const messageEnd = messageTop + (lines.length - 1) * lineHeight;
  canvas.height = messageEnd + (card.sender ? nameHeight : 0) + 90;

  context.fillStyle = '#fffbf1';
  context.fillRect(0, 0, width, canvas.height);
  context.imageSmoothingQuality = 'high';
  context.drawImage(cover, 0, 0, width, coverHeight);
  drawDivider(context, coverHeight + 54);
  if (card.recipient) drawName(context, 'To.', card.recipient, firstRow);
  context.font = bodyFont;
  context.fillStyle = ink;
  lines.forEach((line, index) => context.fillText(line, inset, messageTop + index * lineHeight, textWidth));
  if (card.sender) drawName(context, 'From.', card.sender, messageEnd + nameHeight);

  return new Promise<Blob>((resolve, reject) => {
    canvas.toBlob((blob) => (blob ? resolve(blob) : reject(new Error('PNG unavailable'))), 'image/png');
  });
}
