import { Verify, Import, Issue } from './AdminTools';
import { useState, useEffect } from 'react';
import { api } from './services/api';
import Notices from './Notices';
import campus from './campus.png';
import { EXAM_TIME_OPTIONS } from './services/studentService';

import { useRef } from 'react';
import { motion } from 'motion/react';
import GhostType from './GhostType';
import { useHorizontal, Popup } from './PortalMotion';
import './Admin.css';

const pages = ['Overview', 'Management', 'Requests'];
const tools = [
  'Branches',
  'Courses',
  'Students',
  'Exam slots',
  'Announcements',
  'Verify card',
  'Waiting list',
  'Activity',
];
const headings = {
  Students: ['Student', ['\nRecords']],
  'Exam slots': ['Exam', ['\nSlots']],
  'Verify card': ['Verify', ['\nCard']],
  'Waiting list': ['Waiting', ['\nList']],
  Announcements: ['Send', ['\nUpdates']],
  Activity: ['Office', ['\nActivity']],
};
const heroWords = [' Office'],
  manageWords = ['\nCourses'],
  requestWords = ['\nRequests'];
const time = (id) => id.slice(0, 2) + ':' + id.slice(2);
const unique = (items) => Array.from(new Set(items.filter(Boolean)));
const locked = (s) => s.state?.dateSheet.isLocked;
const rows = (s) => s.state?.courseRows || [];
const branch = (s) => s.state?.profile.branch || 'Unassigned';
function download(records) {
  const quote = (x) =>
    '"' +
    String(x ?? '')
      .replace(/^[\s]*[=+@-]/, "'$&")
      .replaceAll('"', '""') +
    '"';
  const link = document.createElement('a');
  link.href = URL.createObjectURL(
    new Blob(
      ['\uFEFF' + records.map((row) => row.map(quote).join(',')).join('\r\n')],
      { type: 'text/csv' },
    ),
  );
  link.download = 'ExamSlot.csv';
  link.click();
  setTimeout(() => URL.revokeObjectURL(link.href), 1000);
}
function Table({ head, data }) {
  return (
    <table>
      <thead>
        <tr>
          {head.map((h) => (
            <th key={h}>{h}</th>
          ))}
        </tr>
      </thead>
      <tbody>
        {data.map((r, i) => (
          <tr key={i}>
            {r.map((v, j) => (
              <td key={j}>{v}</td>
            ))}
          </tr>
        ))}
      </tbody>
    </table>
  );
}
function Schedule({ items }) {
  return (
    <Table
      head={['Course', 'Date', 'Start', 'Hall', 'Seat', 'Status']}
      data={items.map((r) => [
        r.code,
        r.date,
        time(r.timeId),
        r.hall,
        r.seat || 'Auto',
        r.status,
      ])}
    />
  );
}
function Review({ request: r, run, student, later, busy }) {
  const [remarks, set] = useState('');
  return (
    <section className="panel">
      <small>REQUEST #{r.id}</small>
      <h2>
        {r.studentName} · {r.studentId}
      </h2>
      <p>
        {r.courseTitle} · {r.requestType}
      </p>
      <p>
        {r.currentSlotSummary}{' '}
        {r.requestedSlotSummary && ' → ' + r.requestedSlotSummary}
      </p>
      <p>{r.details}</p>
      <details>
        <summary>Student timetable</summary>
        <Schedule items={rows(student || {})} />
      </details>
      <p>Accepting unlocks the full datesheet for the student to edit.</p>
      <textarea
        placeholder="Remarks for student"
        value={remarks}
        onChange={(e) => set(e.target.value)}
      />
      <div className="line">
        {['Approved', 'Rejected'].map((status) => (
          <button
            key={status}
            disabled={busy}
            onClick={() => run('queue/' + r.id, { remarks, status })}
          >
            {status === 'Approved' ? 'Accept' : 'Decline'}
          </button>
        ))}
        {later && (
          <button disabled={busy} onClick={later}>
            Review later
          </button>
        )}
      </div>
    </section>
  );
}
function Manager({ field, data, save }) {
  const list = data[field],
    course = field === 'courses',
    hall = field === 'halls';
  const [index, edit] = useState(-1);
  const [removing, remove] = useState(null);
  const current = list[index];
  async function submit(e) {
    e.preventDefault();
    const f = new FormData(e.target),
      key = f.get('key').trim();
    if (!key) return;
    const item = course
      ? {
          ...(current || {
            id: crypto.randomUUID(),
            status: 'none',
            hall: data.halls[0].id,
            date: data.dates[0],
            timeId: data.times[0],
          }),
          code: key.toUpperCase(),
          title: f.get('extra').trim(),
        }
      : hall
        ? { id: key, capacity: +f.get('extra') }
        : key;
    const next = { ...data };
    if (field === 'branches' && index >= 0 && key !== current) {
      next.branchInfo = (data.branchInfo || []).map((branch) =>
        branch.name === current ? { ...branch, name: key } : branch);
      next.courses = data.courses.map((c) =>
        c.branch === current ? { ...c, branch: key } : c);
    }
    const form = e.target;
    const saved = await save({
      ...next,
      [field]:
        index < 0
          ? [...list, item]
          : list.map((x, i) => (i === index ? item : x)),
    });
    if (saved) {
      form.reset();
      edit(-1);
    }
  }
  return (
    <section className="panel catalog-editor">
      {removing !== null && (
        <Popup title="Remove this option?" onClose={() => remove(null)}>
          <p>{course ? list[removing].title : hall ? list[removing].id : list[removing]}</p>
          <div className="line">
            <button onClick={() => remove(null)}>Cancel</button>
            <button
              onClick={() => {
                save({
                  ...data,
                  [field]: list.filter((_, i) => i !== removing),
                });
                edit(-1);
                remove(null);
              }}
            >
              Confirm removal
            </button>
          </div>
        </Popup>
      )}
      <form className="line" key={index} onSubmit={submit}>
        <input
          required
          maxLength={70}
          name="key"
          type={field === 'dates' ? 'date' : 'text'}
          placeholder={
            course ? 'Course code' : hall ? 'Hall code' : 'Branch name'
          }
          defaultValue={course ? current?.code : hall ? current?.id : current}
        />
        {(course || hall) && (
          <input
            required
            name="extra"
            type={hall ? 'number' : 'text'}
            min="1"
            placeholder={hall ? 'Seats' : 'Course title'}
            defaultValue={hall ? current?.capacity : current?.title}
          />
        )}
        <button>{index < 0 ? 'Add' : 'Save changes'}</button>
        {index >= 0 && (
          <button type="button" onClick={() => edit(-1)}>
            Cancel
          </button>
        )}
      </form>
      {list.map((x, i) => (
        <div className="line" key={i}>
          <span>
            {course
              ? x.code + ' · ' + x.title
              : hall
                ? x.id + ' · ' + x.capacity + ' seats'
                : x}
          </span>
          <div>
            <button onClick={() => edit(i)}>Edit</button>{' '}
            <button disabled={list.length === 1} onClick={() => remove(i)}>
              Remove
            </button>
          </div>
        </div>
      ))}
    </section>
  );
}
export default function Queue({ session, onSignOut }) {
  const [page, go] = useState(
      sessionStorage.getItem('checkCard') ? 'Verify card' : 'Branches',
    ),
    [office, load] = useState(null),
    [query, search] = useState(''),
    [department, filter] = useState(''),
    [selected, show] = useState(''),
    [message, say] = useState(''),
    [busy, setBusy] = useState(false);
  const { activePanel, trackRef, scrollToPanel, reduceMotion } =
    useHorizontal(!!office);
  useEffect(() => {
    if (!message) return;
    const timer = setTimeout(() => say(''), 4500);
    return () => clearTimeout(timer);
  }, [message]);
  const known = useRef(null),
    fetching = useRef(false);
  const [registrations, register] = useState([]);
  const [deferred, defer] = useState(null);
  const [status, historyFilter] = useState('All');
  useEffect(() => {
    if (office && page === 'Verify card') scrollToPanel(1);
  }, [!!office, scrollToPanel]);
  async function refresh() {
    if (fetching.current) return;
    fetching.current = true;
    try {
      const result = await api(session, 'admin/office');
      if (known.current) {
        const added = result.students.filter((s) => !known.current.has(s.id));
        if (added.length) register((old) => [...old, ...added]);
      }
      known.current = new Set(result.students.map((s) => s.id));
      load(result);
    } catch (e) {
      say(e.message);
    } finally {
      fetching.current = false;
    }
  }
  useEffect(() => {
    refresh();
    const timer = setInterval(refresh, 2000);
    return () => clearInterval(timer);
  }, [session]);
  function visit(p) {
    say('');
    if (p === 'Requests') return scrollToPanel(2);
    go(p);
    show('');
    scrollToPanel(1);
  }
  async function run(path, body, method = 'POST') {
    if (busy) return;
    say('');
    setBusy(true);
    try {
      const result = await api(session, 'admin/' + path, method, body);
      say(
        result?.sent !== undefined
          ? 'Queued for ' + result.sent + ' students.'
          : path.startsWith('queue/')
            ? 'Decision sent to the student.'
            : 'Changes saved.',
      );
      await refresh();
      return true;
    } catch (e) {
      say(
        path === 'catalog'
          ? 'Could not save. Check duplicates, current bookings and catalog revisions.'
          : e.message,
      );
      return false;
    } finally {
      setBusy(false);
    }
  }
  if (!office)
    return (
      <div className="dash-shell">
        {message || 'Loading exam office…'}
        <button onClick={onSignOut}>Sign out</button>
      </div>
    );
  const { students, requests, catalog } = office,
    { data, revision } = catalog;
  const save = (next) => run('catalog', { revision, data: next }, 'PUT');
  const pending = requests.filter((x) => x.status === 'Pending'),
    first = pending[0],
    registration = registrations[0];
  const departments = unique(students.map((s) => s.department));
  const student = students.find((s) => s.id === selected);
  const matches = students.filter(
    (s) =>
      (!department || s.department === department) &&
      [s.id, s.email, s.name, branch(s)]
        .join(' ')
        .toLowerCase()
        .includes(query.toLowerCase()),
  );
  const report = [
    ['Student', 'ID', 'Department', 'Branch', 'Locked', 'Selected'],
    ...matches.map((s) => [
      s.name,
      s.id,
      s.department,
      branch(s),
      locked(s) ? 'Yes' : 'No',
      rows(s).filter((r) => r.status === 'done').length,
    ]),
  ];
  const popup = first && first.id !== deferred;
  const review = first && (
    <Review
      key={first.id}
      request={first}
      run={run}
      busy={busy}
      student={students.find((s) => s.id === first.studentId)}
      later={popup ? () => defer(first.id) : null}
    />
  );
  const dismissRegistration = () => register((old) => old.slice(1));
  return (
    <div className="dash-shell admin-shell">
      <img src={campus} className="dash-bg-image" alt="" />
      <header
        className={
          'inspo-topbar ' + (activePanel === 2 ? 'is-split-requests' : '')
        }
      >
        <div className="inspo-brand">EXAMSLOT</div>
        <nav className="inspo-topnav" aria-label="Administrator pages">
          {pages.map((name, i) => (
            <button
              key={name}
              className={
                'inspo-nav-btn ' + (activePanel === i ? 'is-active' : '')
              }
              aria-current={activePanel === i ? 'page' : undefined}
              onClick={() => scrollToPanel(i)}
            >
              {name}
              {i === 2 && pending.length ? ' · ' + pending.length : ''}
            </button>
          ))}
        </nav>
        <div className="inspo-user-wrap">
          <Notices
            session={session}
            visit={(kind) =>
              visit(kind === 'Request' ? 'Requests' : 'Students')
            }
          />
          <div className="inspo-user-chip">
            <div className="inspo-avatar">{session.name[0]}</div>
            <span>{session.name}</span>
          </div>
          <button className="inspo-signout" onClick={onSignOut}>
            Sign out
          </button>
        </div>
        <div aria-hidden="true" className="page-rule">
          <span
            style={{ transform: 'translateX(' + activePanel * 100 + '%)' }}
          />
        </div>
      </header>
      <main ref={trackRef} className="horiz-track" aria-label="Exam office">
        <section id="panel-hero" className="horiz-panel panel-hero">
          <motion.div
            className="hero-subtitle-wrap"
            initial={reduceMotion ? false : { x: 18 }}
            animate={{ x: 0 }}
            transition={{
              duration: 0.85,
              ease: [0.22, 1, 0.36, 1],
              delay: 0.1,
            }}
          >
            <p className="hero-subtitle">
              Manage branches and courses, review student requests and send
              decisions from the exam office.
            </p>
          </motion.div>

          <motion.div
            className="hero-title-wrap"
            initial={reduceMotion ? false : { y: 18 }}
            animate={{ y: 0 }}
            transition={{
              duration: 0.8,
              ease: [0.22, 1, 0.36, 1],
              delay: 0.05,
            }}
          >
            <GhostType
              as="h1"
              text="Examination"
              completions={heroWords}
              accentColor="#f5e6cf"
              ghostOpacity={0.42}
              align="left"
              active={activePanel === 0}
            />
          </motion.div>

          <motion.div
            className="hero-meta-wrap"
            initial={reduceMotion ? false : { y: 18 }}
            animate={{ y: 0 }}
            transition={{
              duration: 0.85,
              ease: [0.22, 1, 0.36, 1],
              delay: 0.16,
            }}
          >
            <div className="hero-student-meta">
              <div>
                <span>NAME</span>
                <strong>{session.name}</strong>
              </div>
              <div>
                <span>STUDENTS</span>
                <strong>{students.length}</strong>
              </div>
              <div>
                <span>PENDING</span>
                <strong>{pending.length}</strong>
              </div>
            </div>
          </motion.div>
        </section>

        <section className="horiz-panel panel-slots" aria-label="Management">
          <div className="slots-stage panel-scroll">
            <div className="slots-main">
              <div className="slots-sidebar">
                <GhostType
                  key={page}
                  as="h2"
                  text={headings[page]?.[0] ?? 'Branch &'}
                  completions={headings[page]?.[1] ?? manageWords}
                  accentColor="#d6788d"
                  ghostOpacity={0.36}
                  align="left"
                  active={activePanel === 1}
                />
              </div>
              <div
                className="slots-content office admin-work"
                inert={busy ? '' : undefined}
              >
                <div className="line">
                  <label>
                    Manage{' '}
                    <select
                      aria-label="Manage"
                      value={page}
                      onChange={(e) => {
                        go(e.target.value);
                        show('');
                        say('');
                      }}
                    >
                      {tools.map((t) => (
                        <option key={t}>{t}</option>
                      ))}
                    </select>
                  </label>
                  <button onClick={refresh}>Refresh</button>
                </div>
                <div key={page}>
                  {page === 'Verify card' && <Verify session={session} />}
                  {page === 'Activity' && (
                    <section className="panel">
                      <Table
                        head={['Administrator', 'Action', 'Time']}
                        data={office.activity.map((a) => [
                          a.actor,
                          a.action,
                          new Date(a.created).toLocaleString(),
                        ])}
                      />
                    </section>
                  )}
                  {page === 'Waiting list' && (
                    <section className="panel">
                      <p>
                        Oldest eligible booking first. All exams must fit before
                        a student is promoted.
                      </p>
                      <Table
                        head={['Ticket', 'Student', 'ID']}
                        data={office.waiting.map((w) => [
                          w.ticket,
                          w.name,
                          w.student_id,
                        ])}
                      />
                    </section>
                  )}
                  {['Students', 'Courses'].includes(page) && (
                    <Import
                      students={page === 'Students'}
                      data={data}
                      save={save}
                      run={run}
                    />
                  )}
                  {page === 'Exam slots' && (
                    <form
                      key={revision}
                      className="panel line"
                      onSubmit={(e) => {
                        e.preventDefault();
                        const value = e.target.elements.deadline.value;
                        save({
                          ...data,
                          deadline: value
                            ? new Date(value).toISOString()
                            : null,
                        });
                      }}
                    >
                      <label>
                        Booking deadline ·{' '}
                        {data.deadline
                          ? new Date(data.deadline).toLocaleString()
                          : 'Open'}{' '}
                        <input type="datetime-local" name="deadline" />
                      </label>
                      <button>Save deadline (blank reopens)</button>
                    </form>
                  )}
                  {page === 'Students' && (
                    <section className="panel">
                      <div className="line">
                        <input
                          placeholder="Name, ID, branch or email"
                          value={query}
                          onChange={(e) => search(e.target.value)}
                        />
                        <select
                          value={department}
                          onChange={(e) => filter(e.target.value)}
                        >
                          <option value="">All departments</option>
                          {departments.map((x) => (
                            <option key={x}>{x}</option>
                          ))}
                        </select>
                        <button onClick={() => download(report)}>
                          Export CSV
                        </button>
                        <button onClick={() => window.print()}>
                          Print / PDF
                        </button>
                      </div>
                      {student && (
                        <section className="panel">
                          <h2>{student.name}</h2>
                          <p>
                            {student.email} · {student.id}
                          </p>
                          <Schedule items={rows(student)} />
                          <Issue
                            key={student.id}
                            session={session}
                            student={student}
                          />
                          <div className="line">
                            <button
                              disabled={!locked(student)}
                              onClick={() =>
                                run('students/' + selected + '/unlock', {})
                              }
                            >
                              Unlock sheet
                            </button>
                            <button
                              onClick={() =>
                                run(
                                  'students/' +
                                    selected +
                                    '/' +
                                    (student.active ? 'disable' : 'enable'),
                                  {},
                                )
                              }
                            >
                              {student.active ? 'Deactivate' : 'Activate'}
                            </button>
                            <button onClick={() => show('')}>Close</button>
                          </div>
                        </section>
                      )}
                      <Table
                        head={[...report[0], 'Details']}
                        data={report
                          .slice(1)
                          .map((r) => [
                            ...r,
                            <button onClick={() => show(r[1])}>View</button>,
                          ])}
                      />
                    </section>
                  )}
                  {['Branches', 'Courses', 'Exam slots'].includes(page) && (
                    <Manager
                      key={revision}
                      field={
                        page === 'Exam slots' ? 'dates' : page.toLowerCase()
                      }
                      data={data}
                      save={save}
                    />
                  )}
                  {page === 'Exam slots' && (
                    <section className="panel">
                      <h2>Available start times</h2>
                      <p>
                        Each exam lasts two hours. Select a time to toggle
                        availability.
                      </p>
                      {EXAM_TIME_OPTIONS.map((t) => (
                        <button
                          key={t.id}
                          aria-pressed={data.times.includes(t.id)}
                          className={data.times.includes(t.id) ? 'chosen' : ''}
                          onClick={() =>
                            save({
                              ...data,
                              times: data.times.includes(t.id)
                                ? data.times.filter((x) => x !== t.id)
                                : [...data.times, t.id],
                            })
                          }
                        >
                          {t.startTime}
                        </button>
                      ))}
                    </section>
                  )}
                  {page === 'Announcements' && (
                    <form
                      className="panel"
                      onSubmit={async (e) => {
                        e.preventDefault();
                        const form = e.currentTarget;
                        if (
                          await run('announce', {
                            ...Object.fromEntries(new FormData(form)),
                            when: form.elements.delivery.value
                              ? new Date(
                                  form.elements.delivery.value,
                                ).toISOString()
                              : null,
                          })
                        )
                          form.reset();
                      }}
                    >
                      <h2>Send an update</h2>
                      <p>
                        Choose who should receive this in their notification
                        bell.
                      </p>
                      <select name="audience">
                        <option value="all">All active students</option>
                        {departments.map((x) => (
                          <option key={x} value={'department:' + x}>
                            Department · {x}
                          </option>
                        ))}
                        {data.branches.map((x) => (
                          <option key={x} value={'branch:' + x}>
                            Branch · {x}
                          </option>
                        ))}
                        {data.courses.map((x) => (
                          <option key={x.id} value={'course:' + x.id}>
                            Saved sheets · {x.code}
                          </option>
                        ))}
                        {students
                          .filter((s) => s.active)
                          .map((s) => (
                            <option key={s.id} value={'student:' + s.email}>
                              {s.name} · {s.id}
                            </option>
                          ))}
                      </select>
                      <p>
                        <textarea
                          name="message"
                          required
                          maxLength={1000}
                          placeholder="Write your announcement"
                        />
                      </p>
                      <label>
                        Optional delivery time{' '}
                        <input name="delivery" type="datetime-local" />
                      </label>{' '}
                      <button>Send announcement</button>
                    </form>
                  )}
                </div>
              </div>
            </div>
          </div>
        </section>
        <section
          className="horiz-panel panel-requests"
          aria-label="Student requests"
        >
          <div className="requests-split">
            <div className="requests-left panel-scroll">
              <div className="requests-left-inner office admin-work">
                <div className="line">
                  <h2>{pending.length} pending</h2>
                  <button onClick={refresh}>Refresh</button>
                </div>
                {first ? (
                  popup ? (
                    <p>Reviewing request #{first.id}</p>
                  ) : (
                    review
                  )
                ) : (
                  <p>There are no pending requests.</p>
                )}
                <div className="line">
                  <h2>Request history</h2>
                  <select
                    aria-label="Filter requests"
                    value={status}
                    onChange={(e) => historyFilter(e.target.value)}
                  >
                    <option>All</option>
                    <option>Pending</option>
                    <option value="Approved">Accepted</option>
                    <option value="Rejected">Declined</option>
                  </select>
                </div>
                {requests
                  .filter((r) => status === 'All' || r.status === status)
                  .slice()
                  .reverse()
                  .map((r) => (
                    <details className="request-entry" key={r.id}>
                      <summary>
                        #{r.id} · {r.studentName} ·{' '}
                        {r.status === 'Approved'
                          ? 'Accepted'
                          : r.status === 'Rejected'
                            ? 'Declined'
                            : r.status}
                      </summary>
                      <p>
                        {r.courseTitle} · {r.requestType}
                      </p>
                      <p>{r.details}</p>
                      <p>{r.adminRemarks}</p>
                    </details>
                  ))}
              </div>
            </div>
            <div className="requests-right">
              <GhostType
                as="h2"
                text="Student"
                completions={requestWords}
                accentColor="#7d9d77"
                ghostOpacity={0.34}
                align="left"
                active={activePanel === 2}
              />
              <p className="requests-right-copy">
                Review requests in the order they arrive. Students receive your
                decision and remarks in their portal.
              </p>
            </div>
          </div>
        </section>
      </main>
      {message && !popup && (
        <button role="status" className="admin-message" onClick={() => say('')}>
          {message} ×
        </button>
      )}
      {popup ? (
        <Popup
          key={first.id}
          title="New change request"
          onClose={() => defer(first.id)}
        >
          {review}
          {message && message !== 'Decision sent to the student.' && (
            <p role="status">{message}</p>
          )}
        </Popup>
      ) : (
        registration && (
          <Popup
            key={registration.id}
            title="New student registration"
            onClose={dismissRegistration}
          >
            <p>{registration.name} has registered.</p>
            <p>Student ID · {registration.id}</p>
            <p>Department · {registration.department}</p>
            <div className="line">
              <button
                onClick={() => {
                  visit('Students');
                  show(registration.id);
                  dismissRegistration();
                }}
              >
                View student
              </button>
              <button onClick={dismissRegistration}>Dismiss</button>
            </div>
          </Popup>
        )
      )}
    </div>
  );
}
