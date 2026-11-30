// Kopiert die veröffentlichbare Musik aus assets/legacy/audio nach public/audio (F-33, AGENTS §1.7).
// Nur Einträge aus MANIFEST.json mit publishable=true; der SHA-256 muss passen, sonst bricht der Build ab.
// Läuft vor build und start (npm-Skripte „prebuild“, „prestart“); public/audio ist nicht eingecheckt.
import { createHash } from 'node:crypto';
import { copyFileSync, existsSync, mkdirSync, readFileSync } from 'node:fs';
import { basename, dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const manifest = JSON.parse(readFileSync(join(root, 'assets/legacy/MANIFEST.json'), 'utf8'));
const target = join(root, 'frontend/public/audio');
mkdirSync(target, { recursive: true });

const audio = manifest.assets.filter(
  (a) => a.included && a.publishable === true && a.path?.startsWith('assets/legacy/audio/'),
);
for (const a of audio) {
  const source = join(root, a.path);
  const bytes = readFileSync(source);
  const hash = createHash('sha256').update(bytes).digest('hex');
  if (hash !== a.sha256) {
    console.error(`copy-audio: SHA-256 von ${a.path} passt nicht zum Manifest (${a.id}).`);
    process.exit(1);
  }
  const out = join(target, basename(a.path));
  if (!existsSync(out) || createHash('sha256').update(readFileSync(out)).digest('hex') !== hash) {
    copyFileSync(source, out);
  }
}
console.log(`copy-audio: ${audio.length} Datei(en) nach public/audio`);
