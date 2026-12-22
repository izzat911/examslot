/**
 * Pure schedule, conflict-detection, and chronological sorting helpers
 * for the ExamSlot Student Dashboard.
 */

export function parseTimeToMinutes(time24) {
  if (!time24 || typeof time24 !== 'string') return NaN;
  const [hStr, mStr] = time24.split(':');
  const hours = Number(hStr);
  const minutes = Number(mStr);
  if (!Number.isFinite(hours) || !Number.isFinite(minutes)) return NaN;
  return hours * 60 + minutes;
}

export function formatTime12h(time24) {
  const mins = parseTimeToMinutes(time24);
  if (!Number.isFinite(mins)) return time24 || '';
  const hours24 = Math.floor(mins / 60);
  const minutes = mins % 60;
  const period = hours24 >= 12 ? 'PM' : 'AM';
  const hours12 = hours24 % 12 || 12;
  return `${String(hours12).padStart(2, '0')}:${String(minutes).padStart(2, '0')} ${period}`;
}

export function formatTimeRange(slot) {
  if (!slot) return '';
  return `${formatTime12h(slot.startTime)} – ${formatTime12h(slot.endTime)}`;
}

export function formatExamDate(isoDate) {
  if (!isoDate) return '';
  const [y, m, d] = isoDate.split('-').map(Number);
  if (!y || !m || !d) return isoDate;
  const dt = new Date(y, m - 1, d);
  return dt.toLocaleDateString('en-US', {
    weekday: 'short',
    month: 'short',
    day: 'numeric',
    year: 'numeric',
  });
}

export function getDayName(isoDate) {
  if (!isoDate) return '';
  const [y, m, d] = isoDate.split('-').map(Number);
  if (!y || !m || !d) return '';
  return new Date(y, m - 1, d).toLocaleDateString('en-US', { weekday: 'long' });
}

/**
 * Same-day overlap check: Start1 < End2 AND Start2 < End1.
 * Exact boundary handoffs (e.g. ending at 11:00 AM and starting at 11:00 AM)
 * evaluate to false (non-clashing).
 */
export function slotsOverlap(slotA, slotB) {
  if (!slotA || !slotB) return false;
  if (slotA.date !== slotB.date) return false;
  const start1 = parseTimeToMinutes(slotA.startTime);
  const end1 = parseTimeToMinutes(slotA.endTime);
  const start2 = parseTimeToMinutes(slotB.startTime);
  const end2 = parseTimeToMinutes(slotB.endTime);
  return start1 < end2 && start2 < end1;
}

/**
 * Detects an exact same-day boundary handoff (one ends right when the next begins).
 */
export function isBoundaryHandoff(slotA, slotB) {
  if (!slotA || !slotB || slotA.date !== slotB.date) return false;
  if (slotsOverlap(slotA, slotB)) return false;
  const start1 = parseTimeToMinutes(slotA.startTime);
  const end1 = parseTimeToMinutes(slotA.endTime);
  const start2 = parseTimeToMinutes(slotB.startTime);
  const end2 = parseTimeToMinutes(slotB.endTime);
  return end1 === start2 || end2 === start1;
}

/**
 * Evaluates all selected slots across assigned courses and returns:
 * - conflicts: list of pairwise conflict records
 * - courseConflicts: map of courseId -> array of clashing course descriptions
 * - courseHandoffs: map of courseId -> array of non-clashing boundary handoff notes
 */
export function detectScheduleConflicts(courses, selectedSlotsByCourse) {
  const conflicts = [];
  const courseConflicts = {};
  const courseHandoffs = {};

  for (const c of courses) {
    courseConflicts[c.id] = [];
    courseHandoffs[c.id] = [];
  }

  for (let i = 0; i < courses.length; i += 1) {
    const courseA = courses[i];
    const slotA = courseA.slots.find(
      (s) => s.id === selectedSlotsByCourse[courseA.id],
    );
    if (!slotA) continue;

    for (let j = i + 1; j < courses.length; j += 1) {
      const courseB = courses[j];
      const slotB = courseB.slots.find(
        (s) => s.id === selectedSlotsByCourse[courseB.id],
      );
      if (!slotB) continue;

      if (slotsOverlap(slotA, slotB)) {
        conflicts.push({
          id: `${courseA.id}__${courseB.id}`,
          date: slotA.date,
          courseA,
          slotA,
          courseB,
          slotB,
        });
        courseConflicts[courseA.id].push({
          courseId: courseB.id,
          code: courseB.code,
          title: courseB.title,
          slot: slotB,
        });
        courseConflicts[courseB.id].push({
          courseId: courseA.id,
          code: courseA.code,
          title: courseA.title,
          slot: slotA,
        });
      } else if (isBoundaryHandoff(slotA, slotB)) {
        courseHandoffs[courseA.id].push({
          courseId: courseB.id,
          code: courseB.code,
          title: courseB.title,
          slot: slotB,
        });
        courseHandoffs[courseB.id].push({
          courseId: courseA.id,
          code: courseA.code,
          title: courseA.title,
          slot: slotA,
        });
      }
    }
  }

  return { conflicts, courseConflicts, courseHandoffs };
}

/**
 * Checks whether a candidate slot for `targetCourse` conflicts with any
 * currently selected slot of the other courses.
 */
export function getSlotConflictsWithOthers(
  targetCourseId,
  candidateSlot,
  courses,
  selectedSlotsByCourse,
) {
  const clashingCourses = [];
  for (const other of courses) {
    if (other.id === targetCourseId) continue;
    const otherSlot = other.slots.find(
      (s) => s.id === selectedSlotsByCourse[other.id],
    );
    if (otherSlot && slotsOverlap(candidateSlot, otherSlot)) {
      clashingCourses.push(other);
    }
  }
  return clashingCourses;
}

/**
 * Finds the first available slot for `targetCourse` that has zero overlap
 * with the currently selected slots of all other courses.
 * If `preferDifferent` is true, avoids returning the currently selected slot when possible.
 */
export function findConflictFreeSlot(
  targetCourse,
  courses,
  selectedSlotsByCourse,
  preferDifferent = true,
) {
  const currentSlotId = selectedSlotsByCourse[targetCourse.id];
  const ordered = preferDifferent
    ? [
        ...targetCourse.slots.filter((s) => s.id !== currentSlotId),
        ...targetCourse.slots.filter((s) => s.id === currentSlotId),
      ]
    : targetCourse.slots;

  for (const slot of ordered) {
    const clashes = getSlotConflictsWithOthers(
      targetCourse.id,
      slot,
      courses,
      selectedSlotsByCourse,
    );
    if (clashes.length === 0) {
      return slot;
    }
  }
  return null;
}

/**
 * Builds the student's exam entries sorted chronologically by date then start time.
 */
export function buildChronologicalDateSheet(courses, selectedSlotsByCourse) {
  const entries = [];
  for (const course of courses) {
    const slot = course.slots.find(
      (s) => s.id === selectedSlotsByCourse[course.id],
    );
    if (!slot) continue;
    entries.push({ course, slot });
  }
  entries.sort((a, b) => {
    if (a.slot.date !== b.slot.date) {
      return a.slot.date.localeCompare(b.slot.date);
    }
    const startDiff =
      parseTimeToMinutes(a.slot.startTime) -
      parseTimeToMinutes(b.slot.startTime);
    if (startDiff !== 0) return startDiff;
    return a.course.code.localeCompare(b.course.code);
  });
  return entries;
}

/**
 * Finds other active (`status !== 'none'`) course rows whose date & time range
 * overlap `targetRow` using Start1 < End2 && Start2 < End1.
 */
export function findRowClashes(targetRow, allRows, timeOptionsById) {
  const timeA = timeOptionsById[targetRow.timeId];
  if (!timeA || !targetRow.date) return [];
  const slotA = {
    date: targetRow.date,
    startTime: timeA.startTime,
    endTime: timeA.endTime,
  };

  const clashes = [];
  for (const other of allRows) {
    if (other.id === targetRow.id || other.status === 'none') continue;
    const timeB = timeOptionsById[other.timeId];
    if (!timeB || !other.date) continue;
    const slotB = {
      date: other.date,
      startTime: timeB.startTime,
      endTime: timeB.endTime,
    };
    if (slotsOverlap(slotA, slotB)) {
      clashes.push(other);
    }
  }
  return clashes;
}

/**
 * Computes pairwise conflicts across all active (`status !== 'none'`) course rows.
 */
export function detectRowScheduleConflicts(rows, timeOptionsById) {
  const rowConflicts = {};
  for (const r of rows) rowConflicts[r.id] = [];

  for (let i = 0; i < rows.length; i += 1) {
    const a = rows[i];
    if (a.status === 'none') continue;
    const timeA = timeOptionsById[a.timeId];
    if (!timeA || !a.date) continue;

    for (let j = i + 1; j < rows.length; j += 1) {
      const b = rows[j];
      if (b.status === 'none') continue;
      const timeB = timeOptionsById[b.timeId];
      if (!timeB || !b.date) continue;

      if (
        slotsOverlap(
          { date: a.date, startTime: timeA.startTime, endTime: timeA.endTime },
          { date: b.date, startTime: timeB.startTime, endTime: timeB.endTime },
        )
      ) {
        rowConflicts[a.id].push(b);
        rowConflicts[b.id].push(a);
      }
    }
  }
  return rowConflicts;
}
export function chronological(rows) {
  return [...rows].sort(
    (a, b) => a.date.localeCompare(b.date) || a.timeId.localeCompare(b.timeId),
  );
}
