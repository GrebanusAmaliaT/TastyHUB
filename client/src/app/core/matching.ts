import { RecipeIngredientDto } from '../api/models';

/**
 * Ingredientele care intră în scorul de potrivire, exact ca în căutare (proiectarea 3.6, MatchingQuery):
 * doar cele principale din dicționar, fără cele de bază (sare, piper, ulei, apă, zahăr) și fără cele scrise liber.
 */
export function countedIngredients(list: readonly RecipeIngredientDto[]): RecipeIngredientDto[] {
  const seen = new Set<number>();
  return list.filter((i) => {
    if (i.isOptional || i.isBasic || i.ingredientId == null || seen.has(i.ingredientId)) return false;
    seen.add(i.ingredientId);
    return true;
  });
}

/** Procentul de potrivire (0..100); o rețetă fără ingrediente care contează are 100%, ca pe server. */
export function matchPercent(list: readonly RecipeIngredientDto[], have: ReadonlySet<number>): number {
  const counted = countedIngredients(list);
  if (!counted.length) return 100;
  const ok = counted.filter((i) => have.has(i.ingredientId!)).length;
  return Math.round((ok / counted.length) * 100);
}
