import { detectScheduleConflicts } from '../utils/scheduleUtils.js';
import { getStudentProfileHint } from './authService.js';

/**
 * Decoupled Student Data & Persistence Service.
 * Currently backed by local mock data + localStorage so backend endpoints
 * can be dropped in later without altering Dashboard UI components.
 */

export const BRANCH_OPTIONS = [
  'Computer Science & Engineering',
  'Software Engineering',
  'Data Science & Artificial Intelligence',
  'Electrical Engineering',
  'Mechanical Engineering',
  'Business Administration'
];

export const EXAM_TIME_OPTIONS = [
  { id: '0900', label: '09:00 AM - 11:00 AM', startTime: '09:00', endTime: '11:00' },
  { id: '1000', label: '10:00 AM - 12:00 PM', startTime: '10:00', endTime: '12:00' },
  { id: '1030', label: '10:30 AM - 12:30 PM', startTime: '10:30', endTime: '12:30' },
  { id: '1100', label: '11:00 AM - 01:00 PM', startTime: '11:00', endTime: '13:00' },
  { id: '1400', label: '02:00 PM - 04:00 PM', startTime: '14:00', endTime: '16:00' }
];

export const EXAM_DATE_OPTIONS = [
  { id: '2026-12-14', label: 'Dec 14, 2026' },
  { id: '2026-12-15', label: 'Dec 15, 2026' },
  { id: '2026-12-16', label: 'Dec 16, 2026' },
  { id: '2026-12-17', label: 'Dec 17, 2026' },
  { id: '2026-12-18', label: 'Dec 18, 2026' }
];

export const EXAM_HALL_OPTIONS = [
  { id: 'A-102', label: 'Hall A-102' },
  { id: 'A-105', label: 'Hall A-105' },
  { id: 'B-108', label: 'Hall B-108' },
  { id: 'B-202', label: 'Hall B-202' },
  { id: 'C-301', label: 'Hall C-301' }
];

export const CHANGE_REQUEST_TYPES = [
  'Locked Slot Time Change',
  'Locked Slot Date Change',
  'Seating / Hall Preference',
  'Medical / Emergency Reschedule',
  'Full Date Sheet Unlock'
];

export function buildDefaultCourseRows() {
  return [
    { id: 'cs-301', code: 'CS-301', title: 'Design & Analysis of Algorithms', timeId: '0900', date: '2026-12-14', hall: 'A-102', status: 'none' },
    { id: 'cs-304', code: 'CS-304', title: 'Operating Systems', timeId: '1000', date: '2026-12-14', hall: 'C-301', status: 'none' },
    { id: 'cs-312', code: 'CS-312', title: 'Database Management Systems', timeId: '1030', date: '2026-12-15', hall: 'B-108', status: 'none', hint: true },
    { id: 'cs-318', code: 'CS-318', title: 'Computer Networks', timeId: '0900', date: '2026-12-17', hall: 'B-202', status: 'none' },
    { id: 'cs-322', code: 'CS-322', title: 'Software Engineering', timeId: '1400', date: '2026-12-18', hall: 'A-105', status: 'none' }
  ];
}

export const ASSIGNED_COURSES = [
  {
    id: 'cs-301',
    code: 'CS-301',
    title: 'Design & Analysis of Algorithms',
    credits: 3,
    durationLabel: '2 hrs',
    slots: [
      { id: 'cs301-1', date: '2026-12-14', startTime: '09:00', endTime: '11:00', room: 'Hall A-102' },
      { id: 'cs301-2', date: '2026-12-15', startTime: '09:00', endTime: '11:00', room: 'Hall B-204' },
      { id: 'cs301-3', date: '2026-12-17', startTime: '14:00', endTime: '16:00', room: 'Hall A-105' }
    ]
  },
  {
    id: 'cs-304',
    code: 'CS-304',
    title: 'Operating Systems',
    credits: 3,
    durationLabel: '2 hrs',
    slots: [
      { id: 'cs304-1', date: '2026-12-14', startTime: '10:00', endTime: '12:00', room: 'Hall C-301' },
      { id: 'cs304-2', date: '2026-12-14', startTime: '11:00', endTime: '13:00', room: 'Hall C-302' },
      { id: 'cs304-3', date: '2026-12-16', startTime: '09:00', endTime: '11:00', room: 'Hall A-101' }
    ]
  },
  {
    id: 'cs-312',
    code: 'CS-312',
    title: 'Database Management Systems',
    credits: 3,
    durationLabel: '2 hrs',
    slots: [
      { id: 'cs312-1', date: '2026-12-15', startTime: '10:30', endTime: '12:30', room: 'Hall B-108' },
      { id: 'cs312-2', date: '2026-12-16', startTime: '11:00', endTime: '13:00', room: 'Hall B-201' },
      { id: 'cs312-3', date: '2026-12-18', startTime: '09:00', endTime: '11:00', room: 'Hall A-104' }
    ]
  },
  {
    id: 'cs-318',
    code: 'CS-318',
    title: 'Computer Networks',
    credits: 3,
    durationLabel: '2 hrs',
    slots: [
      { id: 'cs318-1', date: '2026-12-16', startTime: '10:00', endTime: '12:00', room: 'Hall D-101' },
      { id: 'cs318-2', date: '2026-12-17', startTime: '09:00', endTime: '11:00', room: 'Hall B-202' },
      { id: 'cs318-3', date: '2026-12-19', startTime: '14:00', endTime: '16:00', room: 'Hall C-205' }
    ]
  },
  {
    id: 'ma-302',
    code: 'MA-302',
    title: 'Probability & Statistics',
    credits: 3,
    durationLabel: '2 hrs',
    slots: [
      { id: 'ma302-1', date: '2026-12-17', startTime: '13:00', endTime: '15:00', room: 'Hall A-201' },
      { id: 'ma302-2', date: '2026-12-18', startTime: '11:00', endTime: '13:00', room: 'Hall A-203' },
      { id: 'ma302-3', date: '2026-12-21', startTime: '09:00', endTime: '11:00', room: 'Hall B-105' }
    ]
  }
];

const STORAGE_PREFIX = 'examslot_student_state_v1_';
const ADMIN_QUEUE_KEY = 'examslot_admin_approval_queue_v1';

function appendToAdminApprovalQueue(entry) {
  try {
    const raw = localStorage.getItem(ADMIN_QUEUE_KEY);
    const existing = raw ? JSON.parse(raw) : [];
    const queue = Array.isArray(existing) ? existing : [];
    localStorage.setItem(ADMIN_QUEUE_KEY, JSON.stringify([...queue, entry]));
  } catch {
    // Ignore storage quota errors in restricted environments
  }
}

function decodeTokenClaims(token) {
  try {
    const parts = String(token || '').split('.');
    if (parts.length < 2) return {};
    const base64 = parts[1].replace(/-/g, '+').replace(/_/g, '/');
    const json = decodeURIComponent(
      atob(base64)
        .split('')
        .map(c => `%${`00${c.charCodeAt(0).toString(16)}`.slice(-2)}`)
        .join('')
    );
    return JSON.parse(json);
  } catch {
    return {};
  }
}

export function getStudentKey(session) {
  const claims = decodeTokenClaims(session?.token);
  const email =
    claims.email ||
    claims['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress'] ||
    session?.email ||
    session?.name ||
    'student';
  return String(email).trim().toLowerCase();
}

function deriveStudentId(session, studentKey) {
  const claims = decodeTokenClaims(session?.token);
  if (session?.studentId) return session.studentId;
  if (claims?.studentId) return claims.studentId;
  const hint = getStudentProfileHint(studentKey);
  if (hint?.studentId) return hint.studentId;
  if (studentKey === 'student.test@gmail.com') return 'S1001';
  let hash = 0;
  for (let i = 0; i < studentKey.length; i += 1) {
    hash = (hash * 31 + studentKey.charCodeAt(i)) % 9000;
  }
  return `S${1000 + hash}`;
}

function buildInitialState(session, studentKey) {
  const claims = decodeTokenClaims(session?.token);
  const email =
    claims.email ||
    claims['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress'] ||
    session?.email ||
    '';

  return {
    profile: {
      name: session?.name || 'Student',
      studentId: deriveStudentId(session, studentKey),
      email,
      branch: '',
      branchLocked: false
    },
    selectedSlots: {},
    courseRows: buildDefaultCourseRows(),
    dateSheet: {
      isLocked: false,
      savedAt: null,
      referenceId: null
    },
    changeRequests: [
      {
        id: 'req-101',
        queueNumber: 1,
        courseCode: 'CS-304',
        courseTitle: 'Operating Systems',
        requestType: 'Seating / Hall Preference',
        details: 'Requested ground-floor seating in Hall C if available.',
        submittedAt: '2026-12-05T10:15:00.000Z',
        status: 'Approved',
        adminRemarks: 'Accommodated — ground-floor desk reserved in Hall C-302.'
      },
      {
        id: 'req-102',
        queueNumber: 2,
        courseCode: 'CS-312',
        courseTitle: 'Database Management Systems',
        requestType: 'Alternative Exam Slot',
        details: 'Requesting consideration for an afternoon session if opened.',
        submittedAt: '2026-12-06T14:40:00.000Z',
        status: 'Pending',
        adminRemarks: 'Queued for review in arrival order.'
      }
    ]
  };
}

function readStorage(studentKey) {
  try {
    const raw = localStorage.getItem(`${STORAGE_PREFIX}${studentKey}`);
    return raw ? JSON.parse(raw) : null;
  } catch {
    return null;
  }
}

function writeStorage(studentKey, state) {
  try {
    localStorage.setItem(`${STORAGE_PREFIX}${studentKey}`, JSON.stringify(state));
  } catch {
    // Ignore storage quota errors in restricted environments
  }
}

export function loadStudentDashboardState(session) {
  const studentKey = getStudentKey(session);
  const existing = readStorage(studentKey);
  if (existing) {
    // Keep name synced with current authenticated session and ensure courseRows exist
    const synced = {
      ...existing,
      courseRows: Array.isArray(existing.courseRows) && existing.courseRows.length > 0
        ? existing.courseRows
        : buildDefaultCourseRows(),
      profile: {
        ...existing.profile,
        name: session.name
      }
    };
    writeStorage(studentKey, synced);
    return { studentKey, state: synced };
  }
  const initial = buildInitialState(session, studentKey);
  writeStorage(studentKey, initial);
  return { studentKey, state: initial };
}

export function saveCourseRowsSelection(studentKey, currentState, courseRows) {
  if (currentState.dateSheet.isLocked) {
    throw new Error('Date sheet is locked.');
  }
  const next = {
    ...currentState,
    courseRows
  };
  writeStorage(studentKey, next);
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
      branchLocked: true
    }
  };
  writeStorage(studentKey, next);
  return next;
}

export function updateCourseSlotSelection(studentKey, currentState, courseId, slotId) {
  if (currentState.dateSheet.isLocked) {
    throw new Error('Date sheet is locked. Submit a change request to request an admin unlock.');
  }
  const nextSlots = { ...currentState.selectedSlots };
  if (slotId) nextSlots[courseId] = slotId;
  else delete nextSlots[courseId];

  const next = {
    ...currentState,
    selectedSlots: nextSlots
  };
  writeStorage(studentKey, next);
  return next;
}

export function saveAndLockDateSheet(studentKey, currentState, courses) {
  if (currentState.dateSheet.isLocked) {
    throw new Error('Your date sheet is already saved and locked.');
  }
  const missingCourses = courses.filter(c => !currentState.selectedSlots[c.id]);
  if (missingCourses.length > 0) {
    throw new Error('Assign an exam slot for every course before saving.');
  }
  const { conflicts } = detectScheduleConflicts(courses, currentState.selectedSlots);
  if (conflicts.length > 0) {
    throw new Error('Resolve all schedule conflicts before saving your date sheet.');
  }

  const savedAt = new Date().toISOString();
  const referenceId = `DS-${currentState.profile.studentId}-${Date.now().toString().slice(-4)}`;
  const next = {
    ...currentState,
    dateSheet: {
      isLocked: true,
      savedAt,
      referenceId
    }
  };
  writeStorage(studentKey, next);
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
      referenceId
    }
  };
  writeStorage(studentKey, next);
  return next;
}

export function submitChangeRequest(
  studentKey,
  currentState,
  { courseCode, courseTitle, requestType, details, currentSlotSummary = '', requestedSlotSummary = '' }
) {
  const trimmedDetails = (details || '').trim();
  if (!trimmedDetails) {
    throw new Error('Please enter a reason or details for your change request.');
  }
  const nextQueueNumber =
    currentState.changeRequests.reduce((max, item) => Math.max(max, item.queueNumber || 0), 0) + 1;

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
    adminRemarks: 'Awaiting administrator review (FIFO queue).'
  };

  // Preserve strict FIFO arrival order (oldest first, newest appended at the end)
  const next = {
    ...currentState,
    changeRequests: [...currentState.changeRequests, newRequest]
  };
  writeStorage(studentKey, next);
  appendToAdminApprovalQueue(newRequest);
  return next;
}

/**
 * Service hook reserved for administrator unlock workflow.
 */
export function unlockStudentDateSheet(studentKey, currentState) {
  const next = {
    ...currentState,
    dateSheet: {
      ...currentState.dateSheet,
      isLocked: false
    }
  };
  writeStorage(studentKey, next);
  return next;
}
