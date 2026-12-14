import { Component, OnDestroy, OnInit, computed, inject, input, signal, viewChild } from '@angular/core';
import {
  AbstractControl, FormArray, FormControl, FormGroup, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, ValidatorFn
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { CdkDragDrop, DragDropModule } from '@angular/cdk/drag-drop';
import { TextFieldModule } from '@angular/cdk/text-field';
import { MatStepper, MatStepperModule } from '@angular/material/stepper';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Subscription, debounceTime } from 'rxjs';
import { Api } from '../../api/api';
import { apiRecipesIdGet, apiRecipesIdPhotoDelete, apiRecipesIdPhotoPost, apiRecipesIdPut, apiRecipesPost } from '../../api/functions';
import { IngredientDto, RecipeDetailDto, RecipeInput } from '../../api/models';
import { AuthStore } from '../../core/auth.store';
import { MetaStore } from '../../core/meta.store';
import { Ui } from '../../core/ui.service';
import { parseError } from '../../core/errors';
import { RecipeLimits, V } from '../../core/validators';
import { minutes, recipeLink, relativeTime } from '../../core/format';
import { errorOf } from '../../shared/field-error';
import { IngredientPicker } from '../../shared/ingredient-picker';
import { CountPipe } from '../../shared/count.pipe';

type IngredientRow = FormGroup<{
  ingredientId: FormControl<number | null>;
  freeTextName: FormControl<string | null>;
  name: FormControl<string>;
  quantity: FormControl<number | null>;
  unit: FormControl<string>;
  isOptional: FormControl<boolean>;
}>;

interface Draft {
  savedAt: string;
  about: Record<string, unknown>;
  ingredients: { ingredientId: number | null; freeTextName: string | null; name: string; quantity: number | null; unit: string; isOptional: boolean }[];
  steps: string[];
}

const MAX_PHOTO = 5 * 1024 * 1024;
const norm = (s: string) => s.normalize('NFD').replace(/[̀-ͯ]/g, '').trim().toLowerCase();

/** Validări la nivel de listă (aceleași mesaje ca RecipeInputValidator pe server). */
const ingredientsValidator: ValidatorFn = (c: AbstractControl): ValidationErrors | null => {
  const rows = (c as FormArray).getRawValue() as Draft['ingredients'];
  if (rows.length < 2) return { msg: 'Adaugă cel puțin 2 ingrediente.' };
  if (rows.length > RecipeLimits.maxIngredients) return { msg: `Poți adăuga cel mult ${RecipeLimits.maxIngredients} de ingrediente.` };
  const ids = rows.filter((r) => r.ingredientId != null).map((r) => r.ingredientId);
  const free = rows.filter((r) => r.ingredientId == null).map((r) => norm(r.freeTextName ?? ''));
  if (new Set(ids).size !== ids.length || new Set(free).size !== free.length) return { msg: 'Același ingredient apare de două ori.' };
  return null;
};

const stepsValidator: ValidatorFn = (c: AbstractControl): ValidationErrors | null => {
  const steps = (c as FormArray).getRawValue() as string[];
  if (steps.filter((s) => s?.trim()).length < 1) return { msg: 'Adaugă cel puțin un pas.' };
  if (steps.length > RecipeLimits.maxSteps) return { msg: `Poți adăuga cel mult ${RecipeLimits.maxSteps} de pași.` };
  return null;
};

const stepTextValidator: ValidatorFn = (c) => {
  const v: string = c.value ?? '';
  if (v.trim().length < 5) return { msg: 'Fiecare pas trebuie să aibă cel puțin 5 caractere.' };
  if (v.length > 1000) return { msg: 'Un pas poate avea cel mult 1000 de caractere.' };
  return null;
};

@Component({
  selector: 'app-publish',
  imports: [
    ReactiveFormsModule, RouterLink, DragDropModule, TextFieldModule, MatStepperModule, MatFormFieldModule, MatInputModule, MatSelectModule,
    MatButtonModule, MatButtonToggleModule, MatIconModule, MatCheckboxModule, MatProgressSpinnerModule, IngredientPicker, CountPipe],
  templateUrl: './publish.html',
  styleUrl: './publish.scss'
})
export class PublishPage implements OnInit, OnDestroy {
  /** Parametrul de rută /publica/:id (mod editare). */
  id = input<string | undefined>();

  private fb = inject(NonNullableFormBuilder);
  private api = inject(Api);
  auth = inject(AuthStore);
  private router = inject(Router);
  private ui = inject(Ui);
  metaStore = inject(MetaStore);

  stepper = viewChild<MatStepper>('stepper');
  errorOf = errorOf;
  minutes = minutes;

  editId = computed(() => {
    const n = Number(this.id());
    return Number.isInteger(n) && n > 0 ? n : null;
  });
  loading = signal(false);
  saving = signal(false);
  formError = signal<string | null>(null);
  draftOffer = signal<Draft | null>(null);
  existing = signal<RecipeDetailDto | null>(null);

  photo = signal<File | null>(null);
  photoPreview = signal<string | null>(null);
  photoError = signal<string | null>(null);
  removeExistingPhoto = signal(false);

  about = this.fb.group({
    title: this.fb.control('', [V.required('Titlul este obligatoriu.'),
      V.length(3, 120, 'Titlul trebuie să aibă cel puțin 3 caractere.', 'Titlul poate avea cel mult 120 de caractere.')]),
    description: this.fb.control('', [V.maxLength(1000, 'Descrierea poate avea cel mult 1000 de caractere.')]),
    categoryId: new FormControl<number | null>(null, [V.range(1, Number.MAX_SAFE_INTEGER, 'Alege o categorie.')]),
    prepMinutes: new FormControl<number | null>(null, [V.range(1, 600, 'Timpul de preparare trebuie să fie între 1 și 600 de minute.')]),
    difficulty: new FormControl<number | null>(1, [V.range(1, 3, 'Alege dificultatea.')]),
    costLevel: new FormControl<number | null>(1, [V.range(1, 3, 'Alege costul.')]),
    servings: new FormControl<number | null>(4, [V.range(1, 20, 'Numărul de porții trebuie să fie între 1 și 20.')])
  });
  ingredients = new FormArray<IngredientRow>([], [ingredientsValidator]);
  steps = new FormArray<FormControl<string>>([], [stepsValidator]);
  final = this.fb.group({
    rightsConfirmed: this.fb.control(false, [V.mustBeTrue('Confirmă că ești autorul rețetei sau că ai dreptul să o publici.')])
  });

  /** Etapele ingrediente/pași ca grupuri, pentru stepper-ul liniar. */
  ingredientsStep = new FormGroup({ list: this.ingredients });
  stepsStep = new FormGroup({ list: this.steps });

  usedIngredientIds = signal<number[]>([]);
  private subs = new Subscription();

  async ngOnInit() {
    try {
      await this.metaStore.loadMeta();
    } catch (e) {
      this.ui.error(e);
    }
    const editId = this.editId();
    if (editId) {
      await this.loadExisting(editId);
    } else {
      this.addStep();
      const d = this.readDraft();
      if (d && (d.about['title'] || d.ingredients.length || d.steps.some((s) => s.trim()))) this.draftOffer.set(d);
      this.subs.add(
        this.ingredients.valueChanges.pipe(debounceTime(0)).subscribe(() => this.refreshUsed())
      );
      this.subs.add(
        this.about.valueChanges.pipe(debounceTime(600)).subscribe(() => this.saveDraft())
      );
      this.subs.add(this.ingredientsStep.valueChanges.pipe(debounceTime(600)).subscribe(() => this.saveDraft()));
      this.subs.add(this.stepsStep.valueChanges.pipe(debounceTime(600)).subscribe(() => this.saveDraft()));
    }
  }

  ngOnDestroy() {
    this.subs.unsubscribe();
    const p = this.photoPreview();
    if (p?.startsWith('blob:')) URL.revokeObjectURL(p);
  }

  // ---------- Ciornă (localStorage) ----------
  private draftKey() { return `tastyhub.draft.${this.auth.user()?.id ?? 'anon'}`; }

  private readDraft(): Draft | null {
    try {
      const raw = localStorage.getItem(this.draftKey());
      return raw ? (JSON.parse(raw) as Draft) : null;
    } catch {
      return null;
    }
  }

  private saveDraft() {
    if (this.editId() || this.draftOffer()) return; // nu suprascriem ciorna până nu decide utilizatorul
    const d: Draft = {
      savedAt: new Date().toISOString(),
      about: this.about.getRawValue(),
      ingredients: this.ingredients.getRawValue(),
      steps: this.steps.getRawValue()
    };
    localStorage.setItem(this.draftKey(), JSON.stringify(d));
  }

  draftAge(d: Draft) { return relativeTime(d.savedAt); }

  restoreDraft() {
    const d = this.draftOffer();
    if (!d) return;
    this.about.patchValue(d.about as never);
    this.ingredients.clear({ emitEvent: false });
    for (const r of d.ingredients) this.ingredients.push(this.row(r), { emitEvent: false });
    this.steps.clear({ emitEvent: false });
    for (const s of d.steps.length ? d.steps : ['']) this.steps.push(this.stepCtrl(s), { emitEvent: false });
    this.ingredients.updateValueAndValidity();
    this.steps.updateValueAndValidity();
    this.refreshUsed();
    this.draftOffer.set(null);
    this.ui.info('Am restaurat ciorna.');
  }

  discardDraft() {
    localStorage.removeItem(this.draftKey());
    this.draftOffer.set(null);
  }

  // ---------- Editare ----------
  private async loadExisting(id: number) {
    this.loading.set(true);
    try {
      const r = await this.api.invoke(apiRecipesIdGet, { id });
      if (!r.canEdit) {
        this.ui.error('Poți edita doar rețetele tale.');
        this.router.navigateByUrl(recipeLink(r));
        return;
      }
      this.existing.set(r);
      this.about.setValue({
        title: r.title, description: r.description ?? '', categoryId: r.categoryId, prepMinutes: r.prepMinutes,
        difficulty: r.difficulty, costLevel: r.costLevel, servings: r.servings
      });
      for (const i of r.ingredients) {
        this.ingredients.push(this.row({
          ingredientId: i.isFreeText ? null : (i.ingredientId ?? null),
          freeTextName: i.isFreeText ? i.name : null,
          name: i.name, quantity: i.quantity, unit: i.unit, isOptional: i.isOptional
        }));
      }
      for (const s of r.steps) this.steps.push(this.stepCtrl(s.text));
      if (!r.steps.length) this.addStep();
      this.final.controls.rightsConfirmed.setValue(true);
      this.refreshUsed();
      this.subs.add(this.ingredients.valueChanges.subscribe(() => this.refreshUsed()));
    } catch (e) {
      this.ui.error(e);
      this.router.navigateByUrl('/profil');
    } finally {
      this.loading.set(false);
    }
  }

  // ---------- Ingrediente ----------
  private row(v: Draft['ingredients'][number]): IngredientRow {
    return new FormGroup({
      ingredientId: new FormControl<number | null>(v.ingredientId),
      freeTextName: new FormControl<string | null>(v.freeTextName,
        [V.length(2, 60, 'Numele ingredientului trebuie să aibă cel puțin 2 caractere.', 'Numele ingredientului poate avea cel mult 60 de caractere.')]),
      name: new FormControl<string>(v.name, { nonNullable: true }),
      quantity: new FormControl<number | null>(v.quantity, [V.positive('Cantitatea trebuie să fie pozitivă.')]),
      unit: new FormControl<string>(v.unit, {
        nonNullable: true,
        validators: [(c) => (this.units().includes(c.value) ? null : { msg: 'Alege o unitate de măsură din listă.' })]
      }),
      isOptional: new FormControl<boolean>(v.isOptional, { nonNullable: true })
    });
  }

  units = computed(() => this.metaStore.meta()?.units ?? ['g', 'kg', 'ml', 'l', 'lingură', 'linguriță', 'cană', 'bucată', 'cățel', 'legătură', 'felie', 'praf']);

  private refreshUsed() {
    this.usedIngredientIds.set(this.ingredients.getRawValue().map((r) => r.ingredientId).filter((x): x is number => x != null));
  }

  private defaultUnit(i: IngredientDto): string {
    const cat = i.category.toLowerCase();
    if (i.isBasic && /sare|piper/.test(i.name)) return 'praf';
    // cuvinte întregi: „ceapă” conține „apă” și „vinete” conține „vin”, dar nu sunt lichide
    if (/(^|\s)(ulei|lapte|apă|oțet|vin|suc)(\s|$)/.test(i.name)) return 'ml';
    if (/ouă|ou\b/.test(i.name) || /fructe|legume/.test(cat)) return /legume|fructe/.test(cat) ? 'g' : 'bucată';
    return 'g';
  }

  addIngredient(i: IngredientDto) {
    if (this.usedIngredientIds().includes(i.id)) {
      this.ui.info(`„${i.name}” este deja în listă.`);
      return;
    }
    if (this.ingredients.length >= RecipeLimits.maxIngredients) {
      this.ui.error(`Poți adăuga cel mult ${RecipeLimits.maxIngredients} de ingrediente.`);
      return;
    }
    this.ingredients.push(this.row({
      ingredientId: i.id, freeTextName: null, name: i.name, quantity: null, unit: this.defaultUnit(i), isOptional: false
    }));
    this.ingredients.markAsTouched();
  }

  addFreeText(text: string) {
    const name = text.trim();
    if (name.length < 2) return;
    if (this.ingredients.getRawValue().some((r) => norm(r.freeTextName ?? r.name) === norm(name))) {
      this.ui.info(`„${name}” este deja în listă.`);
      return;
    }
    if (this.ingredients.length >= RecipeLimits.maxIngredients) {
      this.ui.error(`Poți adăuga cel mult ${RecipeLimits.maxIngredients} de ingrediente.`);
      return;
    }
    this.ingredients.push(this.row({ ingredientId: null, freeTextName: name.slice(0, 60), name, quantity: null, unit: 'g', isOptional: false }));
    this.ingredients.markAsTouched();
  }

  removeIngredient(i: number) {
    this.ingredients.removeAt(i);
    this.ingredients.markAsTouched();
  }

  // ---------- Pași ----------
  private stepCtrl(text = '') {
    return new FormControl<string>(text, { nonNullable: true, validators: [stepTextValidator] });
  }

  addStep() {
    if (this.steps.length >= RecipeLimits.maxSteps) {
      this.ui.error(`Poți adăuga cel mult ${RecipeLimits.maxSteps} de pași.`);
      return;
    }
    this.steps.push(this.stepCtrl());
    setTimeout(() => {
      const el = document.querySelector<HTMLTextAreaElement>(`[data-test="step-text-${this.steps.length - 1}"]`);
      el?.focus();
    });
  }

  removeStep(i: number) {
    this.steps.removeAt(i);
    if (this.steps.length === 0) this.steps.push(this.stepCtrl());
  }

  moveStep(from: number, to: number) {
    if (to < 0 || to >= this.steps.length || from === to) return;
    const c = this.steps.at(from);
    this.steps.removeAt(from, { emitEvent: false });
    this.steps.insert(to, c);
  }

  dropStep(e: CdkDragDrop<unknown>) { this.moveStep(e.previousIndex, e.currentIndex); }

  // ---------- Navigare între pași ----------
  next(group: AbstractControl) {
    group.markAllAsTouched();
    group.updateValueAndValidity();
    if (group.valid) this.stepper()?.next();
    else this.scrollToFirstError();
  }

  private scrollToFirstError() {
    setTimeout(() => {
      const el = document.querySelector('.mat-step-content .ng-invalid.ng-touched, .mat-step-content .field-error, .mat-step-content .list-error');
      el?.scrollIntoView({ behavior: 'smooth', block: 'center' });
    });
  }

  // ---------- Fotografie ----------
  async onPhoto(ev: Event) {
    const inputEl = ev.target as HTMLInputElement;
    const file = inputEl.files?.[0] ?? null;
    inputEl.value = '';
    this.photoError.set(null);
    if (!file) return;
    if (!['image/jpeg', 'image/png'].includes(file.type)) {
      this.photoError.set('Fotografia trebuie să fie în format JPEG sau PNG.');
      return;
    }
    if (file.size > MAX_PHOTO) {
      this.photoError.set('Fotografia poate avea cel mult 5 MB.');
      return;
    }
    // Verificăm tipul real după primii octeți (nu doar extensia).
    const head = new Uint8Array(await file.slice(0, 8).arrayBuffer());
    const isJpeg = head[0] === 0xff && head[1] === 0xd8 && head[2] === 0xff;
    const isPng = head[0] === 0x89 && head[1] === 0x50 && head[2] === 0x4e && head[3] === 0x47;
    if (!isJpeg && !isPng) {
      this.photoError.set('Fișierul nu este o imagine JPEG sau PNG validă.');
      return;
    }
    const old = this.photoPreview();
    if (old?.startsWith('blob:')) URL.revokeObjectURL(old);
    this.photo.set(file);
    this.photoPreview.set(URL.createObjectURL(file));
    this.removeExistingPhoto.set(false);
  }

  clearPhoto() {
    const old = this.photoPreview();
    if (old?.startsWith('blob:')) URL.revokeObjectURL(old);
    this.photo.set(null);
    this.photoPreview.set(null);
    this.photoError.set(null);
  }

  existingLink() {
    const e = this.existing();
    return e ? recipeLink(e) : '/profil';
  }

  shownPhoto() {
    return this.photoPreview() ?? (this.removeExistingPhoto() ? null : this.existing()?.photoUrl ?? null);
  }

  // ---------- Rezumat ----------
  categoryName() {
    const id = this.about.controls.categoryId.value;
    return this.metaStore.meta()?.categories.find((c) => c.id === id)?.name ?? '—';
  }
  mainCount() { return this.ingredients.getRawValue().filter((r) => !r.isOptional).length; }
  optionalCount() { return this.ingredients.getRawValue().filter((r) => r.isOptional).length; }
  freeTextCount() { return this.ingredients.getRawValue().filter((r) => r.ingredientId == null).length; }
  stepCount() { return this.steps.getRawValue().filter((s) => s.trim()).length; }

  // ---------- Publicare ----------
  private buildInput(): RecipeInput {
    const a = this.about.getRawValue();
    return {
      title: a.title.trim(),
      description: a.description.trim() || null,
      categoryId: a.categoryId ?? 0,
      prepMinutes: Number(a.prepMinutes),
      difficulty: Number(a.difficulty),
      costLevel: Number(a.costLevel),
      servings: Number(a.servings),
      ingredients: this.ingredients.getRawValue().map((r) => ({
        ingredientId: r.ingredientId,
        freeTextName: r.ingredientId == null ? (r.freeTextName ?? r.name).trim() : null,
        quantity: Number(r.quantity),
        unit: r.unit,
        isOptional: r.isOptional
      })),
      steps: this.steps.getRawValue().map((s) => s.trim()).filter((s) => s.length > 0),
      rightsConfirmed: this.final.controls.rightsConfirmed.value
    };
  }

  async publish() {
    this.formError.set(null);
    const groups: AbstractControl[] = [this.about, this.ingredientsStep, this.stepsStep, this.final];
    groups.forEach((g) => g.markAllAsTouched());
    const firstInvalid = groups.findIndex((g) => g.invalid);
    if (firstInvalid >= 0) {
      this.goToStep(firstInvalid);
      return;
    }
    this.saving.set(true);
    const editId = this.editId();
    try {
      const body = this.buildInput();
      const recipe = editId
        ? await this.api.invoke(apiRecipesIdPut, { id: editId, body })
        : await this.api.invoke(apiRecipesPost, { body });
      let photoFailed: string | null = null;
      try {
        const file = this.photo();
        if (file) await this.api.invoke(apiRecipesIdPhotoPost, { id: recipe.id, body: { photo: file } });
        else if (editId && this.removeExistingPhoto() && this.existing()?.photoUrl) {
          await this.api.invoke(apiRecipesIdPhotoDelete, { id: recipe.id });
        }
      } catch (e) {
        photoFailed = parseError(e).message;
      }
      if (!editId) localStorage.removeItem(this.draftKey());
      if (photoFailed) {
        this.ui.error(`Rețeta a fost ${editId ? 'salvată' : 'publicată'}, dar fotografia nu a putut fi încărcată: ${photoFailed}`);
      } else {
        this.ui.ok(editId ? 'Modificările au fost salvate.' : 'Rețeta a fost publicată! Mulțumim că ai împărtășit-o.');
      }
      void this.auth.refresh();
      this.router.navigateByUrl(recipeLink(recipe));
    } catch (e) {
      const err = parseError(e);
      const step = this.applyErrors(err.fieldErrors);
      this.formError.set(err.message);
      if (step != null) this.goToStep(step);
    } finally {
      this.saving.set(false);
    }
  }

  private goToStep(i: number) {
    const s = this.stepper();
    if (!s) return;
    // Stepper-ul liniar nu permite salturi înainte; ne întoarcem pe rând până la pasul cu eroarea.
    while (s.selectedIndex > i) s.previous();
    while (s.selectedIndex < i) {
      const before = s.selectedIndex;
      s.next();
      if (s.selectedIndex === before) break;
    }
    this.scrollToFirstError();
  }

  /** Pune erorile serverului lângă câmpuri; întoarce indexul primului pas cu erori. */
  private applyErrors(errors: Record<string, string[]>): number | null {
    let first: number | null = null;
    const mark = (ctrl: AbstractControl | null, msg: string, step: number) => {
      if (!ctrl) return false;
      ctrl.setErrors({ ...(ctrl.errors ?? {}), server: msg });
      ctrl.markAsTouched();
      first = first == null ? step : Math.min(first, step);
      return true;
    };
    const rest: string[] = [];
    for (const [key, msgs] of Object.entries(errors)) {
      const msg = msgs[0];
      const m = key.match(/^(\w+)(?:\[(\d+)\])?(?:\.(\w+))?$/);
      if (!m) { rest.push(msg); continue; }
      const [, root, idxS, field] = m;
      const idx = idxS != null ? Number(idxS) : null;
      let ok = false;
      if (root in this.about.controls) ok = mark(this.about.get(root), msg, 0);
      else if (root === 'ingredients') {
        if (idx == null) ok = mark(this.ingredients, msg, 1);
        else {
          const row = this.ingredients.at(idx);
          const ctrl = row?.get(field === 'freeTextName' ? 'freeTextName' : field ?? '') ?? row?.get('quantity') ?? null;
          ok = field && ['quantity', 'unit', 'freeTextName'].includes(field) ? mark(ctrl, msg, 1) : mark(this.ingredients, msg, 1);
        }
      } else if (root === 'steps') {
        ok = idx == null ? mark(this.steps, msg, 2) : mark(this.steps.at(this.nonEmptyStepIndex(idx)) ?? this.steps, msg, 2);
      } else if (root === 'rightsConfirmed') ok = mark(this.final.controls.rightsConfirmed, msg, 3);
      if (!ok) rest.push(msg);
    }
    if (rest.length) this.formError.set(rest.join(' '));
    return first;
  }

  /** Serverul numără doar pașii completați; găsim indexul real din formular. */
  private nonEmptyStepIndex(serverIdx: number) {
    let n = -1;
    const vals = this.steps.getRawValue();
    for (let i = 0; i < vals.length; i++) {
      if (vals[i].trim()) n++;
      if (n === serverIdx) return i;
    }
    return serverIdx;
  }
}
