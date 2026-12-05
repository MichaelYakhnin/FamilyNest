import React, { useState } from 'react';
import { Modal, Pressable, StyleSheet, Text, View } from 'react-native';
import { useStrings } from '../i18n';
import {
  addDays,
  firstWeekday,
  formatDay,
  formatMonth,
  isSameDay,
  monthGrid,
  startOfDay,
  weekdayNames,
} from '../utils/day';
import { colors, spacing } from './theme';

type Props = {
  day: Date;
  onChange: (day: Date) => void;
};

/** "‹  Today  ›": steps one day back or forward; the label opens a calendar. */
export function DayPicker({ day, onChange }: Props) {
  const t = useStrings().day;
  const [calendarOpen, setCalendarOpen] = useState(false);
  const today = startOfDay(new Date());
  const isToday = isSameDay(day, today);
  const label = formatDay(day);

  return (
    <View style={styles.bar}>
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={t.previous}
        onPress={() => onChange(addDays(day, -1))}
        hitSlop={8}
        style={styles.arrow}
      >
        <Text style={styles.arrowText}>‹</Text>
      </Pressable>
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={t.choose(label)}
        onPress={() => setCalendarOpen(true)}
        style={({ pressed }) => [styles.label, pressed && styles.pressed]}
      >
        <Text style={styles.labelText}>{label} ▾</Text>
      </Pressable>
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={t.next}
        accessibilityState={{ disabled: isToday }}
        disabled={isToday}
        onPress={() => onChange(addDays(day, 1))}
        hitSlop={8}
        style={styles.arrow}
      >
        <Text style={[styles.arrowText, isToday && styles.disabled]}>›</Text>
      </Pressable>

      {calendarOpen && (
        <CalendarModal
          selected={day}
          today={today}
          onSelect={selected => {
            setCalendarOpen(false);
            onChange(selected);
          }}
          onClose={() => setCalendarOpen(false)}
        />
      )}
    </View>
  );
}

function CalendarModal({
  selected,
  today,
  onSelect,
  onClose,
}: {
  selected: Date;
  today: Date;
  onSelect: (day: Date) => void;
  onClose: () => void;
}) {
  const t = useStrings().day;
  const [month, setMonth] = useState(
    () => new Date(selected.getFullYear(), selected.getMonth(), 1),
  );
  const isCurrentMonth =
    month.getFullYear() === today.getFullYear() &&
    month.getMonth() === today.getMonth();
  const changeMonth = (delta: number) =>
    setMonth(new Date(month.getFullYear(), month.getMonth() + delta, 1));

  return (
    <Modal transparent animationType="fade" onRequestClose={onClose}>
      <Pressable style={styles.backdrop} onPress={onClose}>
        {/* Swallows taps so only the backdrop closes the calendar. */}
        <Pressable style={styles.sheet} onPress={() => undefined}>
          <View style={styles.monthRow}>
            <Pressable
              accessibilityRole="button"
              accessibilityLabel={t.previousMonth}
              onPress={() => changeMonth(-1)}
              hitSlop={8}
              style={styles.arrow}
            >
              <Text style={styles.arrowText}>‹</Text>
            </Pressable>
            <Text style={styles.month} accessibilityRole="header">
              {formatMonth(month)}
            </Text>
            <Pressable
              accessibilityRole="button"
              accessibilityLabel={t.nextMonth}
              accessibilityState={{ disabled: isCurrentMonth }}
              disabled={isCurrentMonth}
              onPress={() => changeMonth(1)}
              hitSlop={8}
              style={styles.arrow}
            >
              <Text
                style={[styles.arrowText, isCurrentMonth && styles.disabled]}
              >
                ›
              </Text>
            </Pressable>
          </View>

          <View style={styles.week}>
            {weekdayNames().map(name => (
              <Text key={name} style={styles.weekday}>
                {name}
              </Text>
            ))}
          </View>
          {monthGrid(month, firstWeekday()).map((row, rowIndex) => (
            <View key={rowIndex} style={styles.week}>
              {row.map((cell, cellIndex) => {
                if (!cell) {
                  return <View key={cellIndex} style={styles.cell} />;
                }
                const future = cell > today;
                const isSelected = isSameDay(cell, selected);
                return (
                  <Pressable
                    key={cellIndex}
                    accessibilityRole="button"
                    accessibilityLabel={formatDay(cell)}
                    accessibilityState={{
                      disabled: future,
                      selected: isSelected,
                    }}
                    disabled={future}
                    onPress={() => onSelect(cell)}
                    style={[styles.cell, isSelected && styles.selected]}
                  >
                    <Text
                      style={[
                        styles.dayText,
                        isSameDay(cell, today) && styles.todayText,
                        future && styles.disabled,
                        isSelected && styles.selectedText,
                      ]}
                    >
                      {cell.getDate()}
                    </Text>
                  </Pressable>
                );
              })}
            </View>
          ))}

          <Pressable
            accessibilityRole="button"
            onPress={onClose}
            style={styles.close}
          >
            <Text style={styles.closeText}>{t.close}</Text>
          </Pressable>
        </Pressable>
      </Pressable>
    </Modal>
  );
}

const styles = StyleSheet.create({
  bar: { flexDirection: 'row', alignItems: 'center' },
  arrow: { paddingHorizontal: spacing.md, paddingVertical: spacing.xs },
  arrowText: { fontSize: 28, lineHeight: 32, color: colors.primary },
  disabled: { color: colors.border },
  label: {
    paddingHorizontal: spacing.sm,
    paddingVertical: spacing.sm,
    borderRadius: 16,
  },
  pressed: { backgroundColor: colors.border },
  labelText: { fontSize: 16, fontWeight: '600', color: colors.text },
  backdrop: {
    flex: 1,
    backgroundColor: 'rgba(0,0,0,0.4)',
    justifyContent: 'center',
    padding: spacing.md,
  },
  sheet: {
    backgroundColor: colors.surface,
    borderRadius: 12,
    padding: spacing.md,
  },
  monthRow: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    marginBottom: spacing.sm,
  },
  month: { fontSize: 17, fontWeight: '600', color: colors.text },
  week: { flexDirection: 'row' },
  weekday: {
    flex: 1,
    textAlign: 'center',
    color: colors.muted,
    fontSize: 13,
    paddingVertical: spacing.xs,
  },
  cell: {
    flex: 1,
    aspectRatio: 1,
    alignItems: 'center',
    justifyContent: 'center',
    borderRadius: 999,
  },
  selected: { backgroundColor: colors.primary },
  dayText: { fontSize: 16, color: colors.text },
  todayText: { color: colors.primary, fontWeight: '700' },
  selectedText: { color: colors.primaryText },
  close: { alignSelf: 'flex-end', padding: spacing.sm, marginTop: spacing.sm },
  closeText: { color: colors.primary, fontSize: 16, fontWeight: '600' },
});
