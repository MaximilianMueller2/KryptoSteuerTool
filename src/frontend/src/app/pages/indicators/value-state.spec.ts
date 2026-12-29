import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { IndicatorApi, IndicatorBoard, IndicatorView } from '../../core/api/indicator-api';
import type { ClassId } from '../../core/navigation/areas';
import { IndicatorStore } from './indicator-store';
import { valueView } from './testing';
import { valueState } from './value-state';

describe('valueState', () => {
  const start = () => {
    const boards: Subject<IndicatorBoard>[] = [];
    const views: { id: string; answer: Subject<IndicatorView> }[] = [];
    const api = {
      board: () => boards[boards.push(new Subject<IndicatorBoard>()) - 1],
      view: (_: ClassId, id: string) => views[views.push({ id, answer: new Subject<IndicatorView>() }) - 1].answer,
      factors: () => new Subject(),
    };
    TestBed.configureTestingModule({ providers: [{ provide: IndicatorApi, useValue: api }] });
    const id = signal('germany');
    const state = TestBed.runInInjectionContext(() => valueState(signal<ClassId>('stocks'), id));
    const answer = <T>(to: Subject<T>, value: T) => {
      to.next(value);
      to.complete();
      TestBed.tick();
    };
    const board = (day: string) => {
      answer(boards.at(-1)!, { assets: [{ id: 'germany', day }, { id: 'japan', day }], records: [], monthRecords: [], missing: [] } as unknown as IndicatorBoard);
    };
    TestBed.tick();
    return { state, id, views, answer, board };
  };
  const view = (day: string) => valueView({ start: '2026-12-01', days: [0, Number(day.slice(8)) - 1], closes: [1, 2] });

  it('fragt beim ersten Besuch nur einmal, egal welche Antwort zuerst kommt', () => {
    const late = start();
    late.board('2026-12-28');
    late.answer(late.views[0].answer, view('2026-12-28'));
    expect(late.views.length).toBe(1);
    expect(late.state.view()?.closes).toEqual([1, 2]);
    TestBed.resetTestingModule();

    const early = start();
    early.answer(early.views[0].answer, view('2026-12-28'));
    early.board('2026-12-28');
    expect(early.views.length).toBe(1);
  });

  it('holt neu, wenn es einen neueren Kurs gibt oder ein anderer Wert gewählt ist', () => {
    const t = start();
    t.answer(t.views[0].answer, view('2026-12-28'));
    t.board('2026-12-28');
    TestBed.inject(IndicatorStore).load('stocks');
    t.board('2026-12-29');
    expect(t.views.map((v) => v.id)).toEqual(['germany', 'germany']);
    t.answer(t.views[1].answer, view('2026-12-29'));
    t.id.set('japan');
    TestBed.tick();
    expect(t.views.map((v) => v.id)).toEqual(['germany', 'germany', 'japan']);
    t.state.retry();
    TestBed.tick();
    expect(t.views.length).toBe(4);
  });
});
