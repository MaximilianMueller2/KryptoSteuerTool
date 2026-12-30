/** Ob ein Kind in einem Teil des Jahres schon `age` Jahre alt ist (`before` = noch jünger). Dieselbe Regel rechnet der Server; hier entscheidet sie nur, was gefragt wird. */
const birthdayOf = (born: string, age: number): string => `${Number(born.slice(0, 4)) + age}${born.slice(4)}`;

export const adultIn = (born: string | null | undefined, year: number): boolean => !!born && birthdayOf(born, 18) <= `${year}-12-01`;

/** Betreuungskosten zählen bis zum 14. Geburtstag. */
export const careCountsIn = (born: string | null | undefined, year: number): boolean => !!born && birthdayOf(born, 14) > `${year}-01-01` && Number(born.slice(0, 4)) <= year;
