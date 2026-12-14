/** Utilitare de afișare în limba română. */
// Etichetele de dificultate/cost și pragurile de joc vin de la server (MetaStore), nu sunt definite aici.

export function minutes(m: number): string {
  if (m < 60) return `${m} min`;
  const h = Math.floor(m / 60), r = m % 60;
  return r ? `${h} h ${r} min` : `${h} h`;
}

export function slugify(text: string): string {
  return text.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase()
    .replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '');
}

export function recipeLink(r: { id: number; slug?: string | null; title?: string | null }): string {
  return `/reteta/${r.id}-${r.slug || slugify(r.title ?? '')}`;
}

/** Formatare a cantităților: 0.5 → „1/2”, 1.25 → „1 1/4”, 333.33 g → „335 g”. */
export function quantity(q: number, unit: string): string {
  if (!isFinite(q) || q <= 0) return '';
  const fractional = ['lingură', 'linguriță', 'cană', 'bucată', 'cățel', 'legătură', 'felie', 'praf', 'kg', 'l'];
  if (fractional.includes(unit)) {
    const whole = Math.floor(q + 1e-9);
    const frac = q - whole;
    const fr = [[0, ''], [0.25, '1/4'], [1 / 3, '1/3'], [0.5, '1/2'], [2 / 3, '2/3'], [0.75, '3/4'], [1, '']] as const;
    let best: (typeof fr)[number] = fr[0];
    for (const f of fr) if (Math.abs(frac - f[0]) < Math.abs(frac - best[0])) best = f;
    const w = best[0] === 1 ? whole + 1 : whole;
    if (Math.abs(frac - best[0]) < 0.07) return [w || '', best[1]].filter(Boolean).join(' ') || '0';
    return (Math.round(q * 10) / 10).toString().replace('.', ',');
  }
  if (q >= 100) return (Math.round(q / 5) * 5).toString();
  if (q >= 10) return Math.round(q).toString();
  return (Math.round(q * 10) / 10).toString().replace('.', ',');
}

export function unitLabel(unit: string, q: number): string {
  const plural: Record<string, string> = {
    'lingură': 'linguri', 'linguriță': 'lingurițe', 'cană': 'căni', 'bucată': 'bucăți',
    'cățel': 'căței', 'legătură': 'legături', 'felie': 'felii', 'praf': 'praf'
  };
  return q > 1 && plural[unit] ? plural[unit] : unit;
}

export function relativeTime(iso: string): string {
  const d = new Date(iso).getTime();
  const s = Math.round((Date.now() - d) / 1000);
  if (s < 60) return 'acum câteva secunde';
  const m = Math.round(s / 60);
  if (m < 60) return m === 1 ? 'acum un minut' : `acum ${m} ${m < 20 ? 'minute' : 'de minute'}`;
  const h = Math.round(m / 60);
  if (h < 24) return h === 1 ? 'acum o oră' : `acum ${h} ${h < 20 ? 'ore' : 'de ore'}`;
  // „ieri” = ziua calendaristică de dinainte, nu „acum ~24–35 de ore”
  const day = (t: number) => { const x = new Date(t); x.setHours(0, 0, 0, 0); return x.getTime(); };
  const days = Math.round((day(Date.now()) - day(d)) / 86400000);
  if (days === 0) return `acum ${plural(h, 'oră', 'ore')}`;
  if (days === 1) return 'ieri';
  if (days < 30) return `acum ${plural(days, 'zi', 'zile')}`;
  return new Date(iso).toLocaleDateString('ro-RO');
}

/** „3 zile 4 ore” până la o dată (numărătoare inversă). */
export function countdown(iso: string, now = Date.now()): string {
  let s = Math.max(0, Math.floor((new Date(iso).getTime() - now) / 1000));
  const d = Math.floor(s / 86400); s -= d * 86400;
  const h = Math.floor(s / 3600); s -= h * 3600;
  const m = Math.floor(s / 60);
  if (d > 0) return `${plural(d, 'zi', 'zile')} ${plural(h, 'oră', 'ore')}`;
  if (h > 0) return `${plural(h, 'oră', 'ore')} ${m} min`;
  return `${m} min`;
}

/** Plural românesc: „1 rețetă”, „5 rețete”, „25 de rețete”. */
export function plural(n: number, one: string, few: string): string {
  return `${n} ${noun(n, one, few)}`;
}

/** Doar substantivul acordat cu n: „rețetă”, „rețete” sau „de rețete” (când numărul e afișat separat). */
export function noun(n: number, one: string, few: string): string {
  if (n === 1) return one;
  const r = n % 100;
  return n === 0 || (r >= 1 && r <= 19) ? few : `de ${few}`;
}
