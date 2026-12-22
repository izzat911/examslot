import assert from 'node:assert/strict';
import {
  buildDefaultCourseRows,
  EXAM_TIME_OPTIONS,
  EXAM_DATE_OPTIONS,
  EXAM_HALL_OPTIONS,
  BRANCH_OPTIONS,
} from './frontend/src/services/studentService.js';
import { slotsOverlap } from './frontend/src/utils/scheduleUtils.js';
const base = process.env.TEST_URL || 'http://localhost:8080';
assert(['localhost', '127.0.0.1'].includes(new URL(base).hostname));
let count = 0;
async function call(path, status, token, body, method = body ? 'POST' : 'GET') {
  const r = await fetch(base + '/api/' + path, {
    method,
    headers: {
      'Content-Type': 'application/json',
      Authorization: 'Bearer ' + (token || ''),
    },
    body: JSON.stringify(body),
  });
  const data = await r.text();
  assert.equal(
    r.status,
    status,
    path + ' got ' + r.status + ' expected ' + status,
  );
  count++;
  return data ? JSON.parse(data) : null;
}
const slot = (date, startTime, endTime) => ({ date, startTime, endTime });
assert(slotsOverlap(slot('a', '09:00', '11:00'), slot('a', '10:00', '12:00')));
assert(!slotsOverlap(slot('a', '09:00', '11:00'), slot('a', '11:00', '13:00')));
assert(!slotsOverlap(slot('a', '09:00', '11:00'), slot('b', '10:00', '12:00')));
const id = String(Date.now());
const student = {
  email: 'example' + id + '@gmail.com',
  studentId: id,
  name: 'Test Student',
  password: 'TestExample123',
  role: 'student',
  department: 'CS',
};
const path = 'student/state';
await call(path, 401);
await call('auth/register', 201, null, student);
await call('auth/register', 409, null, student);
await call('auth/login', 401, null, { ...student, password: 'wrong' });
const token = (await call('auth/login', 200, null, student)).token;
await call('admin/queue', 403, token);
if (process.env.ISOLATED_TEST === 'yes' && process.env.ADMIN_SIGNUP_CODE) {
  const staff = {
    email: 'office' + id + '@gmail.com',
    name: 'Test Administrator',
    department: 'Exam office',
    password: 'TestOnly' + id,
  };
  const signup = { ...staff, adminCode: process.env.ADMIN_SIGNUP_CODE };
  const login = { email: staff.email, password: staff.password, role: 'admin' };
  await call('auth/register-admin', 403, null, staff);
  await call('auth/register-admin', 403, null, { ...staff, adminCode: 'wrong' });
  await call('auth/login', 401, null, login);
  await call('auth/register-admin', 400, null, { ...signup, department: '' });
  await call('auth/register-admin', 409, null, { ...signup, email: student.email });
  await call('auth/login', 200, null, student);
  const created = await call('auth/register-admin', 201, null, signup);
  assert.deepEqual(created, { name: staff.name, role: 'admin' });
  await call('auth/register-admin', 409, null, {
    ...signup, email: staff.email.toUpperCase(), password: 'DifferentPassword',
  });
  await call('auth/login', 401, null, { ...login, role: 'student' });
  const officeLogin = await call('auth/login', 200, null, login);
  assert.equal(officeLogin.role, 'admin');
  await call('admin/office', 200, officeLogin.token);
  await call(path, 403, officeLogin.token);
}
const admin = (
  await call('auth/login', 200, null, {
    role: 'admin',
    email: process.env.ADMIN_EMAIL,
    password: process.env.ADMIN_PASSWORD,
  })
).token;
await call(path, 403, admin);
await call('admin/office', 403, token);
const office = await call('admin/office', 200, admin);
assert.equal(
  office.requests.filter((r) => r.status === 'Pending').length,
  0,
  'Use a clean test queue',
);
assert(
  (await call('notices', 200, admin)).some(
    (n) => n.kind === 'Registration' && n.body.includes(id),
  ),
);
await call('admin/announce', 403, token, {
  audience: 'all',
  message: 'Forbidden',
});
assert.equal(
  (
    await call('admin/announce', 200, admin, {
      audience: 'student:' + student.email,
      message: id,
    })
  ).sent,
  1,
);
const notice = (await call('notices', 200, token)).find((n) => n.body === id);
assert(!notice.seen);
await call('notices/' + notice.id, 204, token, {});
assert(
  (await call('notices', 200, token)).find((n) => n.id === notice.id).seen,
);
await call('admin/students/' + id + '/disable', 204, admin, {});
await call(path, 403, token);
await call('admin/students/' + id + '/enable', 204, admin, {});
assert.equal((await call(path, 200, token)).version, 0);
const state = {
  profile: {
    name: student.name,
    email: student.email,
    studentId: id,
    branch: BRANCH_OPTIONS[0],
    branchLocked: true,
  },
  dateSheet: { isLocked: true },
  courseRows: buildDefaultCourseRows().map((row) => ({
    ...row,
    status: 'done',
  })),
};
const save = (version, status, request) =>
  call(path, status, token, { version, state, request }, 'PUT');
await save(0, 400);
state.courseRows[1].timeId = '1100';
const booking = await save(0, 200);
Object.assign(state, booking.state);
assert(state.courseRows.every((x) => x.seat > 0));
await save(0, 409);
state.dateSheet.isLocked = false;
await save(1, 409);
state.dateSheet.isLocked = true;
await save(1, 200, { details: 'First', status: 'Approved', currentSlotSummary: '09:00 AM · Dec 14 · Hall A' });
await save(2, 200, { details: 'Second' });
const items = await call('admin/queue', 200, admin);
assert.equal(items.length, 2, 'Use an empty test database');
assert.equal(items[0].details, 'First');
assert.equal(items[0].currentSlotSummary, '09:00 AM · Dec 14 · Hall A');
const decide = (i, status, expected) =>
  call('admin/queue/' + items[i].id, expected, admin, {
    status,
    remarks: 'Reviewed',
  });
await decide(1, 'Approved', 409);
await decide(0, 'Rejected', 204);
await decide(1, 'Approved', 204);
assert(
  (await call('notices', 200, token)).some(
    (n) => n.kind === 'Decision' && n.body.includes('Reviewed'),
  ),
);
const after = await call(path, 200, token);
assert.equal(after.state.dateSheet.isLocked, false);
assert.deepEqual(
  after.changeRequests.map((r) => r.status),
  ['Rejected', 'Approved'],
);
assert.equal((await call('admin/queue', 200, admin)).length, 0);
console.log(count + ' HTTP checks and schedule assertions passed');
if (process.env.ISOLATED_TEST === 'yes') {
  const catalog = office.catalog;
  const single = structuredClone(catalog);
  single.data.halls.forEach((h) => (h.capacity = 1));
  await call('admin/catalog', 204, admin, single, 'PUT');
  const second = {
    ...student,
    email: 'second' + id + '@gmail.com',
    studentId: 'S' + id,
  };
  const other = (await call('auth/register', 201, null, second)).token;
  await call(path, 200, other);
  let one = structuredClone(state);
  one.dateSheet = { isLocked: true };
  one.courseRows = buildDefaultCourseRows().map((row,i)=>({...row,date:catalog.data.dates[i],status:"done"}));
  let two = structuredClone(one);
  two.profile.studentId = second.studentId;
  two.profile.email = second.email;
  const clients = [
    { token, state: one, version: after.version, id },
    { token: other, state: two, version: 0, id: second.studentId },
  ];
  const reserve = ({ token, state, version }, wait = false) =>
    fetch(base + '/api/student/state', {
      method: 'PUT',
      headers: {
        Authorization: 'Bearer ' + token,
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({ version, state, wait }),
    });
  const responses = await Promise.all(clients.map((c) => reserve(c)));
  assert.deepEqual(responses.map((x) => x.status).sort(), [200, 422]);
  const index = responses.findIndex((x) => x.ok);
  const winner = clients[index],
    loser = clients[1 - index];
  const ref = (await responses[index].json()).state.dateSheet.referenceId;
  assert.equal((await call('admin/verify/' + ref, 200, admin)).id, winner.id);
  await call('admin/verify/' + ref, 403, loser.token);
  assert.equal((await reserve(loser, true)).status, 200);
  assert((await call('student/seats', 200, loser.token)).ticket);
  await call('admin/students/' + winner.id + '/unlock', 204, admin, {});
  assert.equal(await call('admin/verify/' + ref, 200, admin), null);
  const promoted = await call(path, 200, loser.token);
  assert(promoted.state.dateSheet.isLocked);
  assert(promoted.state.courseRows.every((x) => x.seat === 1));
  await call('admin/students/' + loser.id + '/unlock', 204, admin, {});
  const changed = (await call('admin/office', 200, admin)).catalog;
  changed.data.deadline = '2020-01-01T00:00:00Z';
  await call('admin/catalog', 204, admin, changed, 'PUT');
  winner.version = (await call(path, 200, winner.token)).version;
  assert.equal((await reserve(winner)).status, 422);
  await call(
    'admin/catalog',
    204,
    admin,
    { ...catalog, revision: changed.revision + 1 },
    'PUT',
  );
  await call('admin/import', 204, admin, [
    { ...second, studentId: 'B' + id, email: 'bulk' + id + '@gmail.com' },
  ]);
  const { code } = await call('admin/recovery/' + id, 200, admin, {});
  const change = {
    purpose: 'reset',
    email: student.email,
    code,
    password: 'AnotherPassword123',
  };
  await call('auth/code', 204, null, change);
  await call('auth/code', 400, null, change);
  await call(path, 403, token);
  await call('auth/login', 200, null, {
    ...student,
    password: change.password,
  });
  await call('admin/announce', 200, admin, {
    audience: 'student:' + second.email,
    message: 'Later',
    when: '2099-01-01T00:00:00Z',
  });
  assert(!(await call('notices', 200, other)).some((n) => n.body === 'Later'));
  console.log(
    count +
      ' HTTP checks plus seat race, waiting list and manual booking assertions passed',
  );
}
