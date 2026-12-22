export const BRANCH_OPTIONS = [
  'Computer Science & Engineering',
  'Software Engineering',
  'Data Science & Artificial Intelligence',
  'Electrical Engineering',
  'Mechanical Engineering',
  'Business Administration',
];

export const EXAM_TIME_OPTIONS = [
  {
    id: '0900',
    label: '09:00 AM - 11:00 AM',
    startTime: '09:00',
    endTime: '11:00',
  },
  {
    id: '1000',
    label: '10:00 AM - 12:00 PM',
    startTime: '10:00',
    endTime: '12:00',
  },
  {
    id: '1030',
    label: '10:30 AM - 12:30 PM',
    startTime: '10:30',
    endTime: '12:30',
  },
  {
    id: '1100',
    label: '11:00 AM - 01:00 PM',
    startTime: '11:00',
    endTime: '13:00',
  },
  {
    id: '1400',
    label: '02:00 PM - 04:00 PM',
    startTime: '14:00',
    endTime: '16:00',
  },
];

export const EXAM_DATE_OPTIONS = [
  { id: '2026-12-14', label: 'Dec 14, 2026' },
  { id: '2026-12-15', label: 'Dec 15, 2026' },
  { id: '2026-12-16', label: 'Dec 16, 2026' },
  { id: '2026-12-17', label: 'Dec 17, 2026' },
  { id: '2026-12-18', label: 'Dec 18, 2026' },
];

export const EXAM_HALL_OPTIONS = [
  { id: 'A-102', label: 'Hall A-102' },
  { id: 'A-105', label: 'Hall A-105' },
  { id: 'B-108', label: 'Hall B-108' },
  { id: 'B-202', label: 'Hall B-202' },
  { id: 'C-301', label: 'Hall C-301' },
];

export const CHANGE_REQUEST_TYPES = [
  'Locked Slot Time Change',
  'Locked Slot Date Change',
  'Seating / Hall Preference',
  'Medical / Emergency Reschedule',
  'Full Date Sheet Unlock',
];

export function buildDefaultCourseRows() {
  return [
    {
      id: 'cs-301',
      code: 'CS-301',
      title: 'Design & Analysis of Algorithms',
      timeId: '0900',
      date: '2026-12-14',
      hall: 'A-102',
      status: 'none',
    },
    {
      id: 'cs-304',
      code: 'CS-304',
      title: 'Operating Systems',
      timeId: '1000',
      date: '2026-12-14',
      hall: 'C-301',
      status: 'none',
    },
    {
      id: 'cs-312',
      code: 'CS-312',
      title: 'Database Management Systems',
      timeId: '1030',
      date: '2026-12-15',
      hall: 'B-108',
      status: 'none',
      hint: true,
    },
    {
      id: 'cs-318',
      code: 'CS-318',
      title: 'Computer Networks',
      timeId: '0900',
      date: '2026-12-17',
      hall: 'B-202',
      status: 'none',
    },
    {
      id: 'cs-322',
      code: 'CS-322',
      title: 'Software Engineering',
      timeId: '1400',
      date: '2026-12-18',
      hall: 'A-105',
      status: 'none',
    },
  ];
}

export function loadStudentDashboardState(session, snapshot) {
  const saved = snapshot.state;
  const state = {
    profile: {
      name: session.name,
      email: session.email,
      studentId: session.studentId,
      branch: '',
      branchLocked: false,
    },
    courseRows: snapshot.catalog.data.courses.map((row) => ({
      ...row,
      status: 'none',
    })),
    dateSheet: { isLocked: false, savedAt: null, referenceId: null },
    ...saved,
    changeRequests: snapshot.changeRequests ?? [],
  };
  // A locked sheet is historical. An editable one must track the current catalog.
  if (saved && !state.dateSheet.isLocked) {
    const catalog = snapshot.catalog.data;
    const oldRows = new Map(state.courseRows.map((row) => [row.id, row]));
    state.courseRows = catalog.courses.map((course) => {
      const old = oldRows.get(course.id);
      const valid = old && catalog.dates.includes(old.date) &&
        catalog.times.includes(old.timeId) && catalog.halls.some((h) => h.id === old.hall);
      return valid
        ? { ...old, code: course.code, title: course.title, seat: null }
        : { ...course, status: 'none', seat: null };
    });
  }
  return { studentKey: session.email.trim().toLowerCase(), state };
}
export function saveCourseRowsSelection(studentKey, currentState, courseRows) {
  if (currentState.dateSheet.isLocked) {
    throw new Error('Date sheet is locked.');
  }
  const next = {
    ...currentState,
    courseRows,
  };
  return next;
}

export function saveBranchSelection(studentKey, currentState, branch) {
  if (currentState.profile.branchLocked) {
    throw new Error('Branch has already been locked and cannot be changed.');
  }
  if (!branch) {
    throw new Error('Please choose a branch before saving.');
  }
  const next = {
    ...currentState,
    profile: {
      ...currentState.profile,
      branch,
      branchLocked: true,
    },
  };
  return next;
}
export function lockStudentDateSheet(studentKey, currentState) {
  if (currentState.dateSheet.isLocked) {
    return currentState;
  }
  const savedAt = new Date().toISOString();
  const referenceId = `DS-${currentState.profile.studentId}-${Date.now().toString().slice(-4)}`;
  const next = {
    ...currentState,
    dateSheet: {
      isLocked: true,
      savedAt,
      referenceId,
    },
  };
  return next;
}

export function submitChangeRequest(
  studentKey,
  currentState,
  {
    courseCode,
    courseTitle,
    requestType,
    details,
    currentSlotSummary = '',
    requestedSlotSummary = '',
  },
) {
  const trimmedDetails = (details || '').trim();
  if (!trimmedDetails) {
    throw new Error(
      'Please enter a reason or details for your change request.',
    );
  }
  const nextQueueNumber =
    currentState.changeRequests.reduce(
      (max, item) => Math.max(max, item.queueNumber || 0),
      0,
    ) + 1;

  const newRequest = {
    id: `req-${Date.now()}`,
    queueNumber: nextQueueNumber,
    studentId: currentState.profile.studentId,
    studentName: currentState.profile.name,
    branch: currentState.profile.branch || 'Pending',
    courseCode: courseCode || 'General',
    courseTitle: courseTitle || 'Full Date Sheet',
    requestType: requestType || 'Locked Slot Time Change',
    currentSlotSummary,
    requestedSlotSummary,
    details: trimmedDetails,
    submittedAt: new Date().toISOString(),
    status: 'Pending',
    adminRemarks: 'Awaiting administrator review (FIFO queue).',
  };

  // Preserve strict FIFO arrival order (oldest first, newest appended at the end)
  const next = {
    ...currentState,
    changeRequests: [...currentState.changeRequests, newRequest],
  };
  return next;
}
