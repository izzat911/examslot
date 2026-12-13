const API = 'http://localhost:5000';
const USERS_KEY = 'examslot_local_users_v1';
const PROFILE_HINTS_KEY = 'examslot_student_profile_hints_v1';
const GMAIL_RE = /^[A-Za-z0-9._%+\-]+@gmail\.com$/i;
const SID_RE = /^[A-Z0-9\-]{3,20}$/;

const SEEDED_STUDENTS = [
  {
    email: 'student.test@gmail.com',
    name: 'Test Student',
    role: 'student',
    studentId: 'S1001',
    department: 'Computer Science',
    password: 'student123'
  }
];

function readJson(key, fallback) {
  try {
    const raw = localStorage.getItem(key);
    return raw ? JSON.parse(raw) : fallback;
  } catch {
    return fallback;
  }
}

function writeJson(key, value) {
  try {
    localStorage.setItem(key, JSON.stringify(value));
  } catch {
    // Ignore storage quota errors
  }
}

function loadLocalUsers() {
  const existing = readJson(USERS_KEY, null);
  if (Array.isArray(existing) && existing.length > 0) return existing;
  writeJson(USERS_KEY, SEEDED_STUDENTS);
  return [...SEEDED_STUDENTS];
}

export function saveStudentProfileHint({ email, studentId, department }) {
  if (!email) return;
  const hints = readJson(PROFILE_HINTS_KEY, {});
  hints[email.trim().toLowerCase()] = {
    studentId: (studentId || '').trim().toUpperCase(),
    department: (department || '').trim()
  };
  writeJson(PROFILE_HINTS_KEY, hints);
}

export function getStudentProfileHint(email) {
  if (!email) return null;
  const hints = readJson(PROFILE_HINTS_KEY, {});
  return hints[email.trim().toLowerCase()] || null;
}

function toBase64Url(str) {
  const bytes = new TextEncoder().encode(str);
  let binary = '';
  for (const b of bytes) binary += String.fromCharCode(b);
  return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}

function makeLocalToken(user) {
  const header = toBase64Url(JSON.stringify({ alg: 'none', typ: 'JWT' }));
  const payload = toBase64Url(
    JSON.stringify({
      email: user.email,
      name: user.name,
      role: user.role,
      studentId: user.studentId,
      exp: Math.floor(Date.now() / 1000) + 7200
    })
  );
  return `${header}.${payload}.local`;
}

function registerLocally(payload) {
  if (payload.role !== 'student') {
    return {
      ok: false,
      error: 'Only Student registration is available in offline preview. Switch to the Student side.'
    };
  }

  const name = (payload.name || '').trim();
  const studentId = (payload.studentId || '').trim().toUpperCase();
  const department = (payload.department || '').trim();
  const email = (payload.email || '').trim().toLowerCase();
  const password = payload.password || '';

  if (name.length < 2) return { ok: false, error: 'Enter your full name.' };
  if (!SID_RE.test(studentId)) return { ok: false, error: 'Student ID must be 3 to 20 letters, numbers or dashes.' };
  if (department.length < 2) return { ok: false, error: 'Enter your department.' };
  if (!GMAIL_RE.test(email)) return { ok: false, error: 'Use a Gmail address ending in @gmail.com.' };
  if (password.length < 8) return { ok: false, error: 'Password must be at least 8 characters.' };

  const users = loadLocalUsers();
  if (users.some(u => u.email === email)) {
    return { ok: false, error: 'That email already has an account. Try signing in.' };
  }
  if (users.some(u => u.studentId === studentId)) {
    return { ok: false, error: 'That student ID is already registered.' };
  }

  const newUser = { email, name, role: 'student', studentId, department, password };
  writeJson(USERS_KEY, [...users, newUser]);
  saveStudentProfileHint({ email, studentId, department });

  return {
    ok: true,
    data: {
      token: makeLocalToken(newUser),
      name: newUser.name,
      role: newUser.role,
      email: newUser.email,
      studentId: newUser.studentId
    }
  };
}

function loginLocally(payload) {
  if (payload.role !== 'student') {
    return {
      ok: false,
      error: 'Only the Student Dashboard is enabled right now. Click the card to switch to Student.'
    };
  }

  const email = (payload.email || '').trim().toLowerCase();
  const password = payload.password || '';
  const users = loadLocalUsers();
  const user = users.find(u => u.email === email && u.role === 'student');

  if (!user || user.password !== password) {
    return { ok: false, error: 'Wrong email or password for this account type.' };
  }

  saveStudentProfileHint({
    email: user.email,
    studentId: user.studentId,
    department: user.department
  });

  return {
    ok: true,
    data: {
      token: makeLocalToken(user),
      name: user.name,
      role: user.role,
      email: user.email,
      studentId: user.studentId
    }
  };
}

async function postApi(path, body) {
  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), 1500);
  try {
    const res = await fetch(`${API}${path}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
      signal: controller.signal
    });
    const data = await res.json().catch(() => ({}));
    return res.ok
      ? { ok: true, data }
      : { ok: false, error: data.error || 'Something went wrong. Try again.' };
  } finally {
    clearTimeout(timeout);
  }
}

export async function registerUser(payload) {
  try {
    const res = await postApi('/api/auth/register', payload);
    if (res.ok && payload.role === 'student') {
      saveStudentProfileHint({
        email: payload.email,
        studentId: payload.studentId,
        department: payload.department
      });
    }
    return res;
  } catch {
    return registerLocally(payload);
  }
}

export async function loginUser(payload) {
  try {
    const res = await postApi('/api/auth/login', payload);
    if (res.ok) {
      return {
        ok: true,
        data: {
          ...res.data,
          email: payload.email
        }
      };
    }
    return res;
  } catch {
    return loginLocally(payload);
  }
}
