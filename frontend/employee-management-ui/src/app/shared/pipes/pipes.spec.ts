import { AgePipe } from './age.pipe';
import { DurationPipe, formatDuration } from './duration.pipe';

describe('DurationPipe', () => {
  const pipe = new DurationPipe();

  it('Minutes_FormatAsHoursAndMinutes', () => {
    expect(pipe.transform(450)).toBe('7h 30m');
    expect(pipe.transform(539)).toBe('8h 59m');
  });

  it('WholeHoursOrUnderAnHour_OmitTheZeroPart', () => {
    expect(pipe.transform(480)).toBe('8h');
    expect(pipe.transform(45)).toBe('45m');
    expect(pipe.transform(0)).toBe('0m');
  });

  it('MissingValue_ShowsThePlaceholder', () => {
    expect(pipe.transform(null)).toBe('—');
    expect(pipe.transform(undefined, 'n/a')).toBe('n/a');
  });

  it('FractionsAndNegatives_AreFlooredAndClamped', () => {
    expect(formatDuration(90.9)).toBe('1h 30m');
    expect(formatDuration(-5)).toBe('0m');
  });
});

describe('AgePipe', () => {
  const pipe = new AgePipe();
  const on = (y: number, m: number, d: number) => new Date(y, m - 1, d);

  it('DayBeforeBirthday_IsStillTheYoungerAge', () => {
    expect(pipe.transform('2000-06-15', on(2026, 6, 14))).toBe(25);
  });

  it('OnTheBirthday_AgeGoesUp', () => {
    expect(pipe.transform('2000-06-15', on(2026, 6, 15))).toBe(26);
  });

  it('Feb29Birthday_CountsFromMarch1InCommonYears', () => {
    expect(pipe.transform('2004-02-29', on(2027, 2, 28))).toBe(22);
    expect(pipe.transform('2004-02-29', on(2027, 3, 1))).toBe(23);
    expect(pipe.transform('2004-02-29', on(2028, 2, 29))).toBe(24);
  });

  it('InvalidOrFutureDate_ReturnsNull', () => {
    expect(pipe.transform('not-a-date', on(2026, 1, 1))).toBeNull();
    expect(pipe.transform('2026-02-30', on(2026, 3, 1))).toBeNull();
    expect(pipe.transform('2030-01-01', on(2026, 1, 1))).toBeNull();
    expect(pipe.transform(null)).toBeNull();
  });

  it('AcceptsDateObjects', () => {
    expect(pipe.transform(on(1990, 12, 31), on(2026, 11, 30))).toBe(35);
  });
});
