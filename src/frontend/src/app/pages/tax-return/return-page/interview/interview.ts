import { Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { Alert } from '../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../core/api/ks-api';
import { ChoiceOption, ChoicePicker } from '../../../../core/choice/choice';
import { StepFrame } from '../../../../core/steps/step-frame/step-frame';
import { Answer, OtherIncomeKind, ProfileData, ProfileDetail, Receipt, ReturnArea, ReturnChild, ReturnInputs, TaxReturnView } from '../../../../core/api/models';
import { InputField, InputKey, PICKS, PickKey, field, pickValue, wageField } from '../../catalog';
import { ProfileFieldBox } from '../../profile-field/profile-field';
import { ProfileField, profileField } from '../../profile-fields';
import { Question, Situation, Step, WORK_WEEKS, answerOf, bundleOf, hasEnough, hasValues, inYear, isOpen, keysOf, knownFrom, profileComplete, progressOf, stepsFor, takesReceipts } from '../../questions';
import { AmountField } from '../amount-field/amount-field';
import { ChildList } from '../child-list/child-list';
import { IncomeChoice } from '../income-choice/income-choice';
import { QuestionList } from '../question-list/question-list';
import { ReceiptBox } from '../receipt-box/receipt-box';
import { WageDocuments } from '../wage-documents/wage-documents';

/**
 * Führt durch die Steuererklärung: immer eine Frage je Bildschirm, mit Fortschritt, „Nein“ und „Später“. Jede Antwort wird sofort gespeichert,
 * man kann also jederzeit aufhören und an derselben Stelle weitermachen. Gefragt wird nur, was zur Person passt und noch nicht bekannt ist.
 */
@Component({
  selector: 'ks-interview',
  imports: [
    Alert, DecimalPipe, NgTemplateOutlet, RouterLink, MatButtonModule, MatIconModule, MatSlideToggleModule,
    AmountField, ChildList, ChoicePicker, IncomeChoice, ProfileFieldBox, QuestionList, ReceiptBox, StepFrame, WageDocuments,
  ],
  templateUrl: './interview.html',
  styleUrl: './interview.scss',
})
export class Interview implements OnInit {
  private readonly api = inject(KsApi);

  readonly view = input.required<TaxReturnView>();
  readonly inputs = input.required<ReturnInputs>();
  readonly areas = input.required<ReadonlySet<ReturnArea>>();
  /** Gespeicherte Stammdaten der Person. */
  readonly person = input.required<ProfileDetail>();
  readonly receipts = input<Receipt[]>([]);

  readonly changed = output<Partial<ReturnInputs>>();
  readonly toggled = output<ReturnArea>();
  readonly updated = output<TaxReturnView>();
  /** Stammdaten sind gespeichert; die Seite behält sie, auch wenn die Fragen kurz verschwinden. */
  readonly personSaved = output<ProfileData>();
  readonly receiptsChange = output<Receipt[]>();
  readonly finished = output<void>();
  readonly allFields = output<void>();

  /** Eigene, noch nicht gespeicherte Eingaben zu den Stammdaten. */
  private readonly typed = signal<ProfileData>({});
  protected readonly profile = computed<ProfileData>(() => ({ ...this.person().data, ...this.typed() }));
  /** Was beim Öffnen schon im Profil stand. Später Beantwortetes bleibt in der Liste, damit man zurückblättern kann. */
  private readonly known = signal<ReadonlySet<string>>(new Set());

  protected readonly situation = computed<Situation>(() => ({ view: this.view(), inputs: this.inputs(), areas: this.areas(), profile: this.profile() }));
  protected readonly steps = computed(() => stepsFor(this.situation(), this.known()));
  protected readonly progress = computed(() => progressOf(this.steps(), this.situation()));

  /** Gewählte Frage; null = Übersicht der Antworten. */
  private readonly current = signal<string | null>(null);
  protected readonly step = computed<Step | null>(() => this.steps().find((s) => s.question.id === this.current()) ?? null);
  protected readonly number = computed(() => this.steps().findIndex((s) => s.question.id === this.current()) + 1);
  /** Nach dem ersten Wechsel springt der Blick immer zur neuen Überschrift. */
  protected readonly moved = signal(false);
  protected readonly progressText = computed(() => `${this.progress()} % beantwortet`);
  protected readonly openText = computed(() => (this.openCount() === 0 ? 'Alle Fragen sind beantwortet' : this.openCount() === 1 ? 'Eine Frage ist noch offen' : `${this.openCount()} Fragen sind noch offen`));
  protected readonly openCount = computed(() => this.steps().filter((s) => isOpen(s.question, this.situation())).length);

  /** Sammelfrage eines Kapitels: die Fragen, um die es geht. Leer heißt, es wird einzeln gefragt. */
  protected readonly bundle = signal<Step[]>([]);
  protected readonly ticks = signal<readonly string[]>([]);
  protected readonly tickOptions = computed<ChoiceOption[]>(() => this.bundle().map(({ question: q }) => ({ id: q.id, label: q.tick!.label, text: q.tick!.text })));
  protected readonly bundleLead = computed(() => `Tippe an, was ${this.view().year} auf dich zutrifft. Nur danach fragt die App genauer.`);
  /** Dort angetippt: Das Ja steht schon, es fehlen nur noch die Angaben. */
  private readonly ticked = signal<ReadonlySet<string>>(new Set());

  /** „Ja“ ist angetippt, aber noch nicht mit „Weiter“ bestätigt. */
  private readonly saidYes = signal<string | null>(null);
  protected readonly answer = computed(() => {
    const q = this.step()?.question;
    if (!q) return null;
    if (this.saidYes() === q.id) return 'yes';
    const saved = answerOf(q, this.situation());
    return ((saved === 'later' || saved === 'carried') && hasValues(q, this.situation())) || (saved === 'later' && this.ticked().has(q.id)) ? 'yes' : saved;
  });
  /** Aus dem Vorjahr übernommen: „Weiter“ bestätigt es. */
  protected readonly carried = computed(() => !!this.step() && this.inputs().answers?.[this.step()!.question.id] === 'carried');
  protected readonly takesReceipts = takesReceipts;
  /** Beträge, die ein „Nein“ entfernt hat: Ein Wechsel zurück auf „Ja“ stellt sie wieder her. */
  private readonly removed = new Map<string, Partial<ReturnInputs>>();

  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);

  protected readonly title = computed(() => inYear(this.step()!.question.title, this.view().year));
  protected readonly lead = computed(() => inYear(this.step()!.question.lead ?? '', this.view().year));
  protected readonly fields = computed(() => (this.step()?.question.fields ?? []).map(field));
  protected readonly rare = computed(() => (this.step()?.question.rare ?? []).map(field));
  protected readonly picks = computed(() => (this.step()?.question.picks ?? []).map((key) => ({ key, field: PICKS[key] })));
  protected readonly boxes = computed<ProfileField[]>(() => (this.step()?.question.profile ?? []).map(profileField));
  protected readonly summaries = computed(() => Object.fromEntries(this.view().areas.filter((a) => a.hasData).map((a) => [a.area, a.summary])) as Partial<Record<ReturnArea, string>>);
  protected readonly coins = computed(() => this.view().areas.filter((a) => (['CryptoSpot', 'CryptoIncome', 'Futures'] as ReturnArea[]).includes(a.area) && this.areas().has(a.area)));
  protected readonly coinChecks = computed(() => this.view().checks.filter((c) => c.target === 'data'));
  protected readonly hasIncome = computed(() => [...this.areas()].some((a) => a !== 'Expenses') || (this.inputs().otherIncomeKinds ?? []).length > 0);
  protected readonly married = computed(() => this.profile().maritalStatus === 'married');
  protected readonly days = [1, 2, 3, 4, 5].map((id) => ({ id, label: String(id) }));
  protected readonly perWeekNow = computed(() => {
    const key = this.step()?.question.weekly;
    return this.days.map((d) => d.id).filter((n) => !!key && this.inputs()[key] === n * WORK_WEEKS);
  });
  protected readonly yesNoOptions: ChoiceOption<'yes' | 'no'>[] = [{ id: 'yes', label: 'Ja' }, { id: 'no', label: 'Nein' }];
  protected readonly chosenAnswer = computed(() => {
    const answer = this.answer();
    return answer === 'yes' || answer === 'no' ? [answer] : [];
  });
  protected readonly tiles = computed<ChoiceOption[]>(() => (this.boxes()[0]?.options ?? []).map(([id, label]) => ({ id, label })));
  protected readonly chosenTile = computed(() => {
    const key = this.step()?.question.profile?.[0];
    const value = key && this.profile()[key];
    return value ? [String(value)] : [];
  });
  protected readonly weeks = WORK_WEEKS;
  protected readonly marriedSince: ProfileField = { key: 'marriedSince', label: 'Verheiratet oder verpartnert seit', type: 'date' };

  ngOnInit(): void {
    this.known.set(knownFrom(this.person().data));
    // Weiter geht es bei der ersten Frage, die noch niemand gesehen hat.
    this.current.set(this.steps().find((s) => [null, 'carried'].includes(answerOf(s.question, this.situation())))?.question.id ?? null);
    this.gather(this.steps());
  }

  /** Steht hier eine Reihe unberührter Ja-Nein-Fragen an, kommt zuerst die Sammelfrage. */
  private gather(rest: Step[]): void {
    this.ticks.set([]);
    const id = this.current();
    // Gerade Angetipptes ist noch unterwegs zum Speichern und gilt trotzdem als gefragt.
    this.bundle.set(id && !this.ticked().has(id) ? bundleOf(rest, id, this.situation()) : []);
  }

  protected tick(id: string): void {
    this.ticks.update((all) => (all.includes(id) ? all.filter((x) => x !== id) : [...all, id]));
  }

  /** Nicht Angetipptes gilt als Nein, das steht über der Auswahl. Angetipptes bleibt offen, bis die Angaben da sind. */
  protected confirmBundle(): void {
    const chosen = new Set(this.ticks());
    this.ticked.update((all) => new Set([...all, ...chosen]));
    const flags = this.bundle().filter((s) => s.question.flag && chosen.has(s.question.id));
    this.leaveBundle((q) => (!chosen.has(q.id) ? 'no' : q.flag ? 'yes' : 'later'), Object.fromEntries(flags.map((s) => [s.question.flag!, true])));
  }

  protected laterBundle(): void {
    this.leaveBundle(() => 'later');
  }

  private leaveBundle(answerFor: (q: Question) => Answer, values: Partial<ReturnInputs> = {}): void {
    const bundle = this.bundle();
    const answers = Object.fromEntries(bundle.map(({ question: q }) => [q.id, answerFor(q)]));
    const asked = new Set(bundle.filter((s) => answers[s.question.id] !== 'later' || !this.ticked().has(s.question.id)).map((s) => s.question.id));
    this.recordAll(answers, values);
    const from = this.steps().findIndex((s) => s.question.id === bundle[0].question.id);
    this.advance(this.steps().slice(from).filter((s) => !asked.has(s.question.id)));
  }

  /** Öffnet eine bestimmte Frage, etwa von einem Hinweis im Ergebnis aus. */
  open(id: string | null): void {
    this.moved.set(true);
    this.saidYes.set(null);
    this.error.set(null);
    this.bundle.set([]);
    this.current.set(id && this.steps().some((s) => s.question.id === id) ? id : null);
  }

  protected found(f: InputField): number | null {
    const value = this.view().wages.values[wageField(f.key)];
    return value === undefined ? null : Math.max(0, value);
  }

  protected set(key: InputKey, value: number | null): void {
    const q = this.step()?.question;
    // Ein eingetragener Betrag ist ein Ja, auch wenn niemand mehr „Weiter“ drückt.
    if (q?.kind === 'yesno' && value !== null) this.record(q, 'yes', { [key]: value });
    else this.changed.emit({ [key]: value });
  }

  protected setPick(q: Question, key: PickKey, value: string | null): void {
    this.record(q, 'yes', { [key]: pickValue(key, value) });
  }

  protected setChildren(q: Question, children: ReturnChild[]): void {
    this.record(q, 'yes', { children });
  }

  protected perWeek(q: Question, n: number): void {
    this.set(q.weekly!, n * WORK_WEEKS);
  }

  protected setKinds(kinds: OtherIncomeKind[]): void {
    this.changed.emit({ otherIncomeKinds: kinds });
  }

  protected yes(q: Question): void {
    if (q.flag) {
      this.record(q, 'yes', { [q.flag]: true });
      this.next(q);
      return;
    }

    this.saidYes.set(q.id);
    const before = this.removed.get(q.id);
    if (before) this.changed.emit(before);
    this.removed.delete(q.id);
  }

  protected no(q: Question): void {
    const keys = keysOf(q).filter((k) => (this.inputs()[k] ?? null) !== null);
    if (keys.length) this.removed.set(q.id, Object.fromEntries(keys.map((k) => [k, this.inputs()[k]])));
    this.record(q, 'no', Object.fromEntries(keys.map((k) => [k, null])));
    this.next(q);
  }

  /** Bestätigt die Frage. Ohne Betrag bleibt sie für später vorgemerkt, damit nichts unbemerkt fehlt. */
  protected confirm(q: Question): void {
    if (q.kind === 'profile') this.saveProfile(q);
    else if (this.yesNo(q) && this.answer() === 'no') this.next(q);
    else {
      this.record(q, this.complete(q) ? (this.yesNo(q) ? 'yes' : 'done') : 'later');
      this.next(q);
    }
  }

  protected readonly yesNo = (q: Question): boolean => q.kind === 'yesno' || q.kind === 'children';

  protected complete(q: Question): boolean {
    if (q.kind === 'profile') return profileComplete(q, this.profile()) && !(q.id === 'marital' && this.married() && !this.profile().marriedSince);
    if (q.kind === 'crypto') return this.coinChecks().every((c) => c.severity !== 'Error');
    return q.kind === 'income' || hasEnough(q, this.situation());
  }

  protected later(q: Question): void {
    this.record(q, 'later');
    this.next(q);
  }

  protected back(): void {
    this.open(this.steps()[this.number() - 2]?.question.id ?? null);
  }

  protected setProfile(key: keyof ProfileData, value: string | null): void {
    this.typed.update((v) => ({ ...v, [key]: value || null }));
  }

  /** Auswahl per Knopf: Damit ist die Frage meist schon beantwortet. */
  protected pick(q: Question, value: string): void {
    if (this.busy()) return;
    this.setProfile(q.profile![0], value);
    if (!(q.id === 'marital' && value === 'married')) this.saveProfile(q);
  }

  private saveProfile(q: Question): void {
    const data = this.profile();
    this.busy.set(true);
    this.error.set(null);
    this.api.saveTaxProfile(this.person().id, { kind: this.person().kind, data, accountIds: this.person().accountIds }).subscribe({
      next: () => {
        this.busy.set(false);
        // Erst werten, dann die eigenen Eingaben leeren: Die gespeicherten Stammdaten kommen erst mit dem nächsten Bildaufbau zurück.
        this.record(q, this.complete(q) ? 'done' : 'later');
        this.next(q);
        this.personSaved.emit(data);
        this.typed.set({});
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }

  private record(q: Question, answer: Answer, values: Partial<ReturnInputs> = {}): void {
    this.recordAll({ [q.id]: answer }, values);
  }

  private recordAll(given: Record<string, Answer>, values: Partial<ReturnInputs>): void {
    const inputs = { ...this.inputs(), ...values, answers: { ...this.inputs().answers, ...given } };
    const after = { ...this.situation(), inputs };
    this.changed.emit({ ...values, answers: inputs.answers, progress: progressOf(stepsFor(after, this.known()), after) });
  }

  /** Weiter zur nächsten Frage, die noch offen ist; danach folgt die Übersicht. */
  private next(q: Question): void {
    const at = this.steps().findIndex((s) => s.question.id === q.id);
    this.advance(this.steps().slice(at + 1));
  }

  private advance(rest: Step[]): void {
    this.open(rest.find((s) => isOpen(s.question, this.situation()))?.question.id ?? null);
    this.gather(rest);
  }
}
