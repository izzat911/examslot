import { Popup, useHorizontal } from './PortalMotion';
import { Recovery } from './Recovery';
import { QRCodeSVG } from 'qrcode.react';
import { chronological } from './utils/scheduleUtils';
import Notices from './Notices';
import { api } from './services/api';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Navigate, useNavigate } from 'react-router-dom';
import { AnimatePresence, motion } from 'motion/react';
import campusBg from './campus.png';
import GhostType from './GhostType';
import {
  BRANCH_OPTIONS,
  CHANGE_REQUEST_TYPES,
  EXAM_DATE_OPTIONS,
  EXAM_HALL_OPTIONS,
  EXAM_TIME_OPTIONS as ALL_TIMES,
  loadStudentDashboardState,
  lockStudentDateSheet,
  saveBranchSelection,
  saveCourseRowsSelection,
  submitChangeRequest,
} from './services/studentService';
import {
  detectRowScheduleConflicts,
  findRowClashes,
} from './utils/scheduleUtils';
import './Dashboard.css';

const PANELS = [
  { id: 'panel-hero', label: 'Overview' },
  { id: 'panel-slots', label: 'Branch & Slots' },
  { id: 'panel-requests', label: 'Change Requests' },
];

const HERO_GHOST_COMPLETIONS = [' Datesheet'];
const SLOTS_GHOST_COMPLETIONS = ['\nSlot\nSelection'];
const REQUESTS_GHOST_COMPLETIONS = ['\nRequest'];

const TIME_OPTIONS_BY_ID = Object.fromEntries(ALL_TIMES.map((t) => [t.id, t]));
const DATE_OPTIONS_BY_ID = Object.fromEntries(
  EXAM_DATE_OPTIONS.map((d) => [d.id, d]),
);
const HALL_OPTIONS_BY_ID = Object.fromEntries(
  EXAM_HALL_OPTIONS.map((h) => [h.id, h]),
);

function formatQueueDate(iso) {
  if (!iso) return '';
  try {
    return new Date(iso).toLocaleString('en-US', {
      month: 'short',
      day: 'numeric',
      year: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
    });
  } catch {
    return iso;
  }
}

function isValidStudentSession(session) {
  return Boolean(
    session && session.token && session.name && session.role === 'student',
  );
}

function ChevronIcon({ className = '' }) {
  return (
    <svg
      aria-hidden="true"
      width="13"
      height="13"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      className={className}
    >
      <path d="m6 9 6 6 6-6" />
    </svg>
  );
}

function CaretTriangleIcon({ expanded = false }) {
  return (
    <svg
      aria-hidden="true"
      width="9"
      height="6"
      viewBox="0 0 9 6"
      fill="currentColor"
      className={`course-row-caret ${expanded ? 'is-expanded' : ''}`}
    >
      <path d="M4.5 6 0 0h9L4.5 6z" />
    </svg>
  );
}

function ClockIcon() {
  return (
    <svg
      aria-hidden="true"
      width="14"
      height="14"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      className="slot-ico slot-ico--center"
    >
      <circle cx="12" cy="12" r="9" />
      <path d="M12 7v5l3 2" />
    </svg>
  );
}

function CalendarIcon() {
  return (
    <svg
      aria-hidden="true"
      width="14"
      height="14"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      className="slot-ico slot-ico--center"
    >
      <rect x="3" y="5" width="18" height="16" rx="2" />
      <path d="M3 10h18M8 3v4M16 3v4" />
    </svg>
  );
}

function PinIcon() {
  return (
    <svg
      aria-hidden="true"
      width="14"
      height="14"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      className="slot-ico slot-ico--center"
    >
      <path d="M20 10c0 6-8 12-8 12s-8-6-8-12a8 8 0 0 1 16 0z" />
      <circle cx="12" cy="10" r="3" />
    </svg>
  );
}

function PrintIcon() {
  return (
    <svg
      aria-hidden="true"
      width="14"
      height="14"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
    >
      <polyline points="6 9 6 2 18 2 18 9" />
      <path d="M6 18H4a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2h-2" />
      <rect x="6" y="14" width="12" height="8" />
    </svg>
  );
}

export default function Dashboard({ session, onSignOut }) {
  const navigate = useNavigate();
  const [snapshot, setSnapshot] = useState(null);
  const [error, setError] = useState('');
  useEffect(() => {
    api(session, 'student/state')
      .then(setSnapshot)
      .catch((e) => setError(e.message));
  }, [session]);
  const validSession = isValidStudentSession(session);

  useEffect(() => {
    if (!validSession && session) {
      onSignOut();
    }
  }, [validSession, session, onSignOut]);

  if (!validSession) {
    return <Navigate to="/login" replace />;
  }

  if (!snapshot)
    return (
      <main style={{ background: 'white', color: '#123', padding: 40 }}>
        {error || 'Loading timetable…'}{' '}
        <button onClick={onSignOut}>Sign out</button>
      </main>
    );
  return (
    <StudentDashboardInner
      snapshot={snapshot}
      session={session}
      onSignOut={() => {
        onSignOut();
        navigate('/login', { replace: true });
      }}
    />
  );
}

function StudentDashboardInner({ session, onSignOut, snapshot }) {
  const { activePanel, trackRef, scrollToPanel, reduceMotion } =
    useHorizontal();
  const [submitted, confirmSubmission] = useState(null);
  const [decision, setDecision] = useState(null);
  const handled = useRef(new Set());
  const initial = useMemo(
    () => loadStudentDashboardState(session, snapshot),
    [session, snapshot],
  );
  const catalog = snapshot.catalog.data;
  const BRANCH_OPTIONS = catalog.branches;
  const EXAM_TIME_OPTIONS = ALL_TIMES.filter((t) =>
    catalog.times.includes(t.id),
  );
  const EXAM_HALL_OPTIONS = catalog.halls.map((h) => ({
    id: h.id,
    label: 'Hall ' + h.id,
  }));
  const EXAM_DATE_OPTIONS = catalog.dates.map((id) => ({
    id,
    label: DATE_OPTIONS_BY_ID[id]?.label || id,
  }));
  const studentKey = initial.studentKey;
  const [state, setState] = useState(initial.state);
  const version = useRef(snapshot.version);
  const [busy, setBusy] = useState(false);
  const pending = useRef(false);
  async function persist(next, request) {
    if (pending.current)
      throw Error('Saving the previous change. Please wait.');
    pending.current = true;
    setBusy(true);
    try {
      const result = await api(session, 'student/state', 'PUT', {
        version: version.current,
        state: next,
        request,
      });
      version.current = result.version;
      next = { ...next, ...result.state };
      if (request) {
        const fresh = await api(session, 'student/state');
        version.current = fresh.version;
        next = loadStudentDashboardState(session, fresh).state;
      }
      setState(next);
      return next;
    } finally {
      pending.current = false;
      setBusy(false);
    }
  }

  const toastTimerRef = useRef(null);
  const [branchDraft, setBranchDraft] = useState('');
  const [toastMessage, setToastMessage] = useState('');
  const [expandedRowId, setExpandedRowId] = useState(
    () => initial.state.courseRows[0]?.id || 'cs-301',
  );

  // Change request form & queue state
  const [reqCourseId, setReqCourseId] = useState(
    () => initial.state.courseRows[0]?.id || 'general',
  );
  const [reqType, setReqType] = useState(CHANGE_REQUEST_TYPES[0]);
  const [reqTimeId, setReqTimeId] = useState('');
  const [reqDate, setReqDate] = useState('');
  const [reqHall, setReqHall] = useState('');
  const [reqDetails, setReqDetails] = useState('');
  const [expandedReqId, setExpandedReqId] = useState(null);

  useEffect(() => {
    try {
      const raw = localStorage.getItem(
        `examslot_change_req_draft_${studentKey}`,
      );
      if (!raw) return;
      const draft = JSON.parse(raw);
      if (draft.reqCourseId) setReqCourseId(draft.reqCourseId);
      if (draft.reqType) setReqType(draft.reqType);
      if (typeof draft.reqTimeId === 'string') setReqTimeId(draft.reqTimeId);
      if (typeof draft.reqDate === 'string') setReqDate(draft.reqDate);
      if (typeof draft.reqHall === 'string') setReqHall(draft.reqHall);
      if (typeof draft.reqDetails === 'string') setReqDetails(draft.reqDetails);
    } catch {
      // Ignore malformed draft
    }
  }, [studentKey]);

  const rows = state.courseRows;
  const branchLocked = state.profile.branchLocked;
  const dateSheetLocked = Boolean(state.dateSheet?.isLocked);
  const changeRequests = state.changeRequests || [];
  const activeBranchValue = branchLocked ? state.profile.branch : branchDraft;

  const rowConflicts = useMemo(
    () => detectRowScheduleConflicts(rows, TIME_OPTIONS_BY_ID),
    [rows],
  );

  const selectedCount = useMemo(
    () => rows.filter((r) => r.status !== 'none').length,
    [rows],
  );

  const say = useCallback((message) => {
    clearTimeout(toastTimerRef.current);
    setToastMessage(message);
    toastTimerRef.current = setTimeout(() => setToastMessage(''), 3200);
  }, []);

  useEffect(
    () => () => {
      clearTimeout(toastTimerRef.current);
    },
    [],
  );

  const updateRow = async (index, patch) => {
    const updated = rows.map((r, j) => (j === index ? { ...r, ...patch } : r));
    try {
      const nextState = saveCourseRowsSelection(studentKey, state, updated);
      await persist(nextState);
    } catch (err) {
      say(err.message);
    }
    return updated;
  };

  const handleFieldChange = async (index, key, value) => {
    const target = rows[index];
    const nextStatus = target.status === 'done' ? 'picked' : target.status;
    const updated = await updateRow(index, {
      [key]: value,
      seat: null,
      status: nextStatus,
      hint: false,
    });

    if (nextStatus !== 'none') {
      const clashes = findRowClashes(
        updated[index],
        updated,
        TIME_OPTIONS_BY_ID,
      );
      if (clashes.length > 0) {
        say(
          `Time clash with ${clashes.map((c) => c.code).join(', ')}. Pick another time or date.`,
        );
      }
    }
  };

  const handleRowAction = (index) => {
    const target = rows[index];
    if (target.status === 'done') {
      updateRow(index, { status: 'picked' });
      return;
    }

    const clashes = findRowClashes(target, rows, TIME_OPTIONS_BY_ID);
    if (clashes.length > 0) {
      say(
        `Time clash with ${clashes.map((c) => c.code).join(', ')}. Pick another time or date.`,
      );
      return;
    }

    const nextStatus = target.status === 'none' ? 'picked' : 'done';
    updateRow(index, { status: nextStatus, hint: false });
  };

  const handleLockBranch = async () => {
    if (branchLocked) {
      say('Your branch is already locked.');
      return;
    }
    if (!branchDraft) {
      say('Select a branch first.');
      return;
    }
    try {
      const next = saveBranchSelection(studentKey, state, branchDraft);
      await persist(next);
      setBranchDraft('');
      say('Branch locked.');
    } catch (err) {
      say(err.message);
    }
  };

  const handleSaveDraft = async () => {
    try {
      const next = saveCourseRowsSelection(studentKey, state, rows);
      await persist(next);
      say('Draft saved.');
    } catch (err) {
      say(err.message);
    }
  };

  const handlePrintDatesheet = () => {
    say('Preparing printable datesheet...');
    setTimeout(() => {
      window.print();
    }, 80);
  };

  const handleConfirmAndProceed = async () => {
    if (dateSheetLocked) {
      say(
        'Your slots are locked. Submit a request on Change Requests to modify a slot.',
      );
      scrollToPanel(2);
      return;
    }
    if (!branchLocked) {
      say('Lock your academic branch first.');
      return;
    }
    if (selectedCount < rows.length) {
      say(`Select slots for all ${rows.length} courses first.`);
      return;
    }
    const anyClash = rows.some((r) => (rowConflicts[r.id] || []).length > 0);
    if (anyClash) {
      say('Resolve all time clashes before confirming.');
      return;
    }
    if (rows.some((r) => r.status !== 'done')) {
      say('Confirm every selected slot first.');
      return;
    }
    const locked = lockStudentDateSheet(studentKey, {
      ...state,
      courseRows: rows.map((row) => ({ ...row, seat: null })),
    });
    try {
      await persist(locked);
    } catch (e) {
      say(e.message);
      return;
    }
    say(
      `All ${rows.length} slots confirmed & locked. Need changes later? Use Change Requests.`,
    );
  };

  const handleSaveChangeRequestDraft = () => {
    try {
      localStorage.setItem(
        `examslot_change_req_draft_${studentKey}`,
        JSON.stringify({
          reqCourseId,
          reqType,
          reqTimeId,
          reqDate,
          reqHall,
          reqDetails,
        }),
      );
      say('Change request draft saved.');
    } catch {
      say('Could not save draft.');
    }
  };

  const handleSubmitChangeRequest = async (e) => {
    e.preventDefault();
    const selectedCourse = rows.find((r) => r.id === reqCourseId);
    const isFullUnlock =
      reqCourseId === 'general' || reqType === 'Full Date Sheet Unlock';

    let currentSlotSummary = '';
    if (selectedCourse && !isFullUnlock) {
      const curTime =
        TIME_OPTIONS_BY_ID[selectedCourse.timeId]?.label ||
        selectedCourse.timeId;
      const curDate =
        DATE_OPTIONS_BY_ID[selectedCourse.date]?.label || selectedCourse.date;
      const curHall =
        HALL_OPTIONS_BY_ID[selectedCourse.hall]?.label || selectedCourse.hall;
      currentSlotSummary = `${curTime} · ${curDate} · ${curHall}`;
    }

    let requestedSlotSummary = '';
    if (selectedCourse && !isFullUnlock && (reqTimeId || reqDate || reqHall)) {
      const prefTime =
        TIME_OPTIONS_BY_ID[reqTimeId || selectedCourse.timeId]?.label;
      const prefDate =
        DATE_OPTIONS_BY_ID[reqDate || selectedCourse.date]?.label;
      const prefHall =
        HALL_OPTIONS_BY_ID[reqHall || selectedCourse.hall]?.label;
      requestedSlotSummary = [prefTime, prefDate, prefHall]
        .filter(Boolean)
        .join(' · ');
    }

    try {
      let next = submitChangeRequest(studentKey, state, {
        courseCode: isFullUnlock
          ? 'General'
          : selectedCourse?.code || 'General',
        courseTitle: isFullUnlock
          ? 'Full Date Sheet'
          : selectedCourse?.title || 'Full Date Sheet',
        requestType: reqType,
        details: reqDetails,
        currentSlotSummary,
        requestedSlotSummary,
      });
      next = await persist(next, next.changeRequests.at(-1));
      try {
        localStorage.removeItem(`examslot_change_req_draft_${studentKey}`);
      } catch {
        // Ignore storage errors
      }
      const created = next.changeRequests[next.changeRequests.length - 1];
      if (created?.id) {
        setExpandedReqId(created.id);
      }
      setReqTimeId('');
      setReqDate('');
      setReqHall('');
      setReqDetails('');
      confirmSubmission(created?.queueNumber ?? next.changeRequests.length);
    } catch (err) {
      say(err.message);
    }
  };

  async function checkDecision(feed) {
    if (
      decision ||
      submitted ||
      pending.current ||
      document.querySelector('dialog[open]')
    )
      return;
    const note = feed.find(
      (n) => n.kind === 'Decision' && !n.seen && !handled.current.has(n.id),
    );
    if (!note) return;
    const fresh = await api(session, 'student/state');
    if (pending.current || fresh.version < version.current) return;
    const record = fresh.changeRequests.find(
      (r) => r.id === Number(note.body.match(/#(\d+)/)?.[1]),
    );
    if (!record) return;
    version.current = fresh.version;
    setState(loadStudentDashboardState(session, fresh).state);
    setDecision({ note, record });
  }
  async function dismissDecision(view = false) {
    handled.current.add(decision.note.id);
    setDecision(null);
    if (view) scrollToPanel(1);
    try {
      await api(session, 'notices/' + decision.note.id, 'POST');
    } catch {
      say('Could not mark notification as read.');
    }
  }
  const selectedRequestCourse = rows.find((r) => r.id === reqCourseId);
  const selectedCourseDisplay = selectedRequestCourse
    ? `${selectedRequestCourse.code} — ${selectedRequestCourse.title} (${
        TIME_OPTIONS_BY_ID[selectedRequestCourse.timeId]?.label ||
        selectedRequestCourse.timeId
      }, ${DATE_OPTIONS_BY_ID[selectedRequestCourse.date]?.label || selectedRequestCourse.date}, ${
        HALL_OPTIONS_BY_ID[selectedRequestCourse.hall]?.label ||
        selectedRequestCourse.hall
      })`
    : 'General — Full Date Sheet Unlock';
  const selectedPrefTimeLabel = reqTimeId
    ? TIME_OPTIONS_BY_ID[reqTimeId]?.label || reqTimeId
    : 'Keep current time';
  const selectedPrefDateLabel = reqDate
    ? DATE_OPTIONS_BY_ID[reqDate]?.label || reqDate
    : 'Keep current date';
  const selectedPrefHallLabel = reqHall
    ? HALL_OPTIONS_BY_ID[reqHall]?.label || reqHall
    : 'Keep current hall';

  const avatarInitial = (state.profile.name || 'S')
    .trim()
    .charAt(0)
    .toUpperCase();

  return (
    <div className="dash-shell" inert={busy ? '' : undefined} aria-busy={busy}>
      {/* Full-screen fixed animated university background for Panel 1 */}
      <img src={campusBg} alt="" aria-hidden="true" className="dash-bg-image" />

      {/* Top Header Bar */}
      <header
        className={`inspo-topbar ${activePanel === 2 ? 'is-split-requests' : ''}`}
      >
        <div className="inspo-brand">EXAMSLOT</div>
        <nav className="inspo-topnav" aria-label="Primary pages">
          {PANELS.map((p, idx) => (
            <button
              key={p.id}
              type="button"
              className={`inspo-nav-btn ${activePanel === idx ? 'is-active' : ''}`}
              aria-current={activePanel === idx ? 'page' : undefined}
              onClick={() => scrollToPanel(idx)}
            >
              {p.label}
            </button>
          ))}
        </nav>

        <div className="inspo-user-wrap">
          <Recovery session={session} verified={snapshot.verified} />
          <Notices
            onFeed={checkDecision}
            session={session}
            visit={(kind) =>
              kind === 'Decision' || kind === 'Timetable' || kind === 'Catalog'
                ? window.location.reload()
                : scrollToPanel(0)
            }
          />
          <div className="inspo-user-chip">
            <div className="inspo-avatar" aria-hidden="true">
              {avatarInitial}
            </div>
            <span>{state.profile.name}</span>
          </div>
          <button type="button" className="inspo-signout" onClick={onSignOut}>
            Sign out
          </button>
        </div>
      </header>

      <main
        ref={trackRef}
        className="horiz-track"
        aria-label="Student Date Sheet Sections"
      >
        {/* Panel 1: Main Hero Landing Screen */}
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
              Confirm your academic branch and select conflict-free exam slots
              for your assigned courses.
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
              completions={HERO_GHOST_COMPLETIONS}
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
                <strong>{state.profile.name}</strong>
              </div>
              <div>
                <span>STUDENT ID</span>
                <strong>{state.profile.studentId}</strong>
              </div>
              <div>
                <span>BRANCH</span>
                <strong>
                  {branchLocked ? state.profile.branch : 'Pending'}
                </strong>
              </div>
            </div>
          </motion.div>
        </section>

        {/* Panel 2: Branch & Course Slot Selection — Split Editorial Accordion Concept */}
        <section
          id="panel-slots"
          className="horiz-panel panel-slots"
          aria-labelledby="slots-heading"
        >
          <div className="slots-stage panel-scroll">
            <div className="slots-main">
              <aside className="slots-sidebar">
                <GhostType
                  as="h2"
                  id="slots-heading"
                  text={'Branch &\nCourse'}
                  completions={SLOTS_GHOST_COMPLETIONS}
                  accentColor="#d6788d"
                  ghostOpacity={0.36}
                  align="left"
                  active={activePanel === 1}
                />
              </aside>

              <div className="slots-content">
                <div className="slots-top-bar">
                  <div role="status" className="slots-count-pill">
                    {selectedCount}/{rows.length} Selected
                  </div>

                  <section className="branch-panel">
                    <label htmlFor="branch-select" className="branch-label">
                      Academic Branch
                    </label>
                    <div className="branch-controls-row">
                      <div className="select-wrap select-wrap--branch">
                        <select
                          id="branch-select"
                          value={activeBranchValue}
                          disabled={branchLocked}
                          onChange={(e) => setBranchDraft(e.target.value)}
                        >
                          <option value="">
                            Select branch (one-time lock)
                          </option>
                          {BRANCH_OPTIONS.map((branch) => (
                            <option key={branch} value={branch}>
                              {branch}
                            </option>
                          ))}
                        </select>
                        <ChevronIcon className="select-chev select-chev--branch" />
                      </div>
                      <button
                        type="button"
                        className="btn-inspo-primary"
                        onClick={handleLockBranch}
                      >
                        {branchLocked
                          ? 'Branch Locked'
                          : 'Confirm & Lock Branch'}
                      </button>
                    </div>
                  </section>
                </div>

                <div className="rows-stack">
                  {rows.map((r, i) => {
                    const isOn = r.status !== 'none';
                    const clashes = rowConflicts[r.id] || [];
                    const hasClash = isOn && clashes.length > 0;
                    const isExpanded = expandedRowId === r.id;

                    let statusText = '';
                    let pillClass = '';
                    if (hasClash) {
                      statusText = `Clash: ${clashes.map((c) => c.code).join(', ')}`;
                      pillClass = 'row-pill--clash';
                    } else if (r.status === 'done') {
                      statusText = '✓ Selected';
                      pillClass = 'row-pill--active';
                    } else if (isOn) {
                      statusText = 'Selected';
                      pillClass = 'row-pill--active';
                    }

                    const actionLabel =
                      r.status === 'done'
                        ? 'Change'
                        : isOn
                          ? 'Confirm'
                          : 'Select Slot';

                    return (
                      <motion.section
                        key={r.id}
                        className={`course-row ${isExpanded ? 'is-expanded' : ''} ${hasClash ? 'is-clash' : isOn ? 'is-selected' : ''}`}
                        initial={reduceMotion ? false : { opacity: 0, y: 10 }}
                        animate={{ opacity: 1, y: 0 }}
                        transition={{
                          duration: 0.35,
                          delay: i * 0.04,
                          ease: 'easeOut',
                        }}
                      >
                        <button
                          type="button"
                          className="course-row-trigger"
                          aria-expanded={isExpanded}
                          aria-controls={`course-panel-${r.id}`}
                          onClick={() =>
                            setExpandedRowId((prev) =>
                              prev === r.id ? null : r.id,
                            )
                          }
                        >
                          <span className="course-row-code">{r.code}</span>
                          <span className="course-row-title">{r.title}</span>
                          <span className="course-row-trigger-right">
                            {(hasClash || isOn) && !isExpanded && (
                              <span className={`row-pill ${pillClass}`}>
                                {statusText}
                              </span>
                            )}
                            <CaretTriangleIcon expanded={isExpanded} />
                          </span>
                        </button>

                        <AnimatePresence initial={false}>
                          {isExpanded && (
                            <motion.div
                              id={`course-panel-${r.id}`}
                              className="course-row-drawer"
                              initial={
                                reduceMotion ? false : { height: 0, opacity: 0 }
                              }
                              animate={{ height: 'auto', opacity: 1 }}
                              exit={
                                reduceMotion
                                  ? undefined
                                  : { height: 0, opacity: 0 }
                              }
                              transition={{
                                duration: 0.24,
                                ease: [0.22, 1, 0.36, 1],
                              }}
                            >
                              <div className="course-row-controls">
                                <div className="select-wrap select-wrap--slot select-wrap--time">
                                  <ClockIcon />
                                  <select
                                    aria-label={`Exam time for ${r.title}`}
                                    value={r.timeId}
                                    onChange={(e) =>
                                      handleFieldChange(
                                        i,
                                        'timeId',
                                        e.target.value,
                                      )
                                    }
                                  >
                                    {EXAM_TIME_OPTIONS.map((t) => (
                                      <option key={t.id} value={t.id}>
                                        {t.label}
                                      </option>
                                    ))}
                                  </select>
                                  <ChevronIcon className="select-chev select-chev--slot" />
                                </div>

                                <div className="select-wrap select-wrap--slot select-wrap--date">
                                  <CalendarIcon />
                                  <select
                                    aria-label={`Exam date for ${r.title}`}
                                    value={r.date}
                                    onChange={(e) =>
                                      handleFieldChange(
                                        i,
                                        'date',
                                        e.target.value,
                                      )
                                    }
                                  >
                                    {EXAM_DATE_OPTIONS.map((d) => (
                                      <option key={d.id} value={d.id}>
                                        {d.label}
                                      </option>
                                    ))}
                                  </select>
                                  <ChevronIcon className="select-chev select-chev--slot" />
                                </div>

                                <div className="select-wrap select-wrap--slot select-wrap--hall">
                                  <PinIcon />
                                  <select
                                    aria-label={`Exam hall for ${r.title}`}
                                    value={r.hall}
                                    onChange={(e) =>
                                      handleFieldChange(
                                        i,
                                        'hall',
                                        e.target.value,
                                      )
                                    }
                                  >
                                    {EXAM_HALL_OPTIONS.map((h) => (
                                      <option key={h.id} value={h.id}>
                                        {h.label}
                                      </option>
                                    ))}
                                  </select>
                                  <ChevronIcon className="select-chev select-chev--slot" />
                                </div>

                                <button
                                  type="button"
                                  className={`btn-row-action ${isOn && !hasClash ? 'is-active' : ''}`}
                                  onClick={() => handleRowAction(i)}
                                >
                                  {actionLabel}
                                </button>

                                {(hasClash || isOn) && (
                                  <span className={`row-pill ${pillClass}`}>
                                    {statusText}
                                  </span>
                                )}
                              </div>
                            </motion.div>
                          )}
                        </AnimatePresence>
                      </motion.section>
                    );
                  })}
                </div>
              </div>
            </div>

            {/* Bottom Action Bar */}
            <footer className="slots-footer">
              <div className="slots-footer-inner">
                <div role="status" className="footer-toast-area">
                  {toastMessage && (
                    <span className="dock-toast">{toastMessage}</span>
                  )}
                </div>
                <div className="slots-footer-actions">
                  <button
                    type="button"
                    className="btn-footer-draft"
                    onClick={handleSaveDraft}
                  >
                    Save Draft
                  </button>
                  <button
                    type="button"
                    className="btn-footer-print"
                    onClick={handlePrintDatesheet}
                  >
                    <PrintIcon />
                    <span>Print Datesheet</span>
                  </button>
                  <button
                    type="button"
                    className="btn-footer-proceed"
                    onClick={handleConfirmAndProceed}
                  >
                    {dateSheetLocked
                      ? 'Slots Locked · Request Change'
                      : 'Confirm & Proceed'}
                  </button>
                </div>
              </div>
            </footer>
          </div>
        </section>

        {/* Panel 3: Two-Tone Editorial Split Change Request Page */}
        <section
          id="panel-requests"
          className="horiz-panel panel-requests"
          aria-labelledby="requests-heading"
        >
          <div className="requests-split">
            {/* Left 60% Deep Burgundy Interactive Pane */}
            <div className="requests-left panel-scroll">
              <div className="requests-left-inner">
                <form
                  id="change-request-form"
                  className="req-top-grid"
                  onSubmit={handleSubmitChangeRequest}
                >
                  {/* Sage-Green Handwritten Sticky Note for Reason */}
                  <div className="reason-sticky-note">
                    <label
                      htmlFor="req-details-input"
                      className="reason-sticky-label"
                    >
                      Reason for Change:
                    </label>
                    <textarea
                      id="req-details-input"
                      className="reason-sticky-input"
                      placeholder="Medical appointment / overlapping schedule."
                      value={reqDetails}
                      onChange={(e) => setReqDetails(e.target.value)}
                    />
                  </div>

                  {/* Minimal Borderless Dropdown Fields */}
                  <div className="req-fields-col">
                    <div className="req-field-group">
                      <label
                        htmlFor="req-course-select"
                        className="req-field-label"
                      >
                        Course / Locked Slot
                      </label>
                      <div className="req-ghost-select req-ghost-select--multiline">
                        <span className="req-ghost-value">
                          {selectedCourseDisplay}
                        </span>
                        <CaretTriangleIcon />
                        <select
                          id="req-course-select"
                          value={reqCourseId}
                          onChange={(e) => setReqCourseId(e.target.value)}
                        >
                          {rows.map((r) => {
                            const tLabel =
                              TIME_OPTIONS_BY_ID[r.timeId]?.label || r.timeId;
                            const dLabel =
                              DATE_OPTIONS_BY_ID[r.date]?.label || r.date;
                            const hLabel =
                              HALL_OPTIONS_BY_ID[r.hall]?.label || r.hall;
                            return (
                              <option key={r.id} value={r.id}>
                                {r.code} — {r.title} ({tLabel}, {dLabel},{' '}
                                {hLabel})
                              </option>
                            );
                          })}
                          <option value="general">
                            General — Full Date Sheet Unlock
                          </option>
                        </select>
                      </div>
                    </div>

                    <div className="req-field-group">
                      <label
                        htmlFor="req-type-select"
                        className="req-field-label"
                      >
                        Request Type
                      </label>
                      <div className="req-ghost-select">
                        <span className="req-ghost-value">{reqType}</span>
                        <CaretTriangleIcon />
                        <select
                          id="req-type-select"
                          value={reqType}
                          onChange={(e) => setReqType(e.target.value)}
                        >
                          {CHANGE_REQUEST_TYPES.map((type) => (
                            <option key={type} value={type}>
                              {type}
                            </option>
                          ))}
                        </select>
                      </div>
                    </div>

                    <div className="req-field-group">
                      <span className="req-field-label">
                        Preferred New Slot
                      </span>
                      <div className="req-inline-pickers">
                        <div className="req-ghost-select req-ghost-select--compact">
                          <span className="req-ghost-value">
                            {selectedPrefTimeLabel}
                          </span>
                          <CaretTriangleIcon />
                          <select
                            aria-label="Preferred exam time"
                            value={reqTimeId}
                            disabled={
                              reqCourseId === 'general' ||
                              reqType === 'Full Date Sheet Unlock'
                            }
                            onChange={(e) => setReqTimeId(e.target.value)}
                          >
                            <option value="">Keep current time</option>
                            {EXAM_TIME_OPTIONS.map((t) => (
                              <option key={t.id} value={t.id}>
                                {t.label}
                              </option>
                            ))}
                          </select>
                        </div>

                        <div className="req-ghost-select req-ghost-select--compact">
                          <span className="req-ghost-value">
                            {selectedPrefDateLabel}
                          </span>
                          <CaretTriangleIcon />
                          <select
                            aria-label="Preferred exam date"
                            value={reqDate}
                            disabled={
                              reqCourseId === 'general' ||
                              reqType === 'Full Date Sheet Unlock'
                            }
                            onChange={(e) => setReqDate(e.target.value)}
                          >
                            <option value="">Keep current date</option>
                            {EXAM_DATE_OPTIONS.map((d) => (
                              <option key={d.id} value={d.id}>
                                {d.label}
                              </option>
                            ))}
                          </select>
                        </div>

                        <div className="req-ghost-select req-ghost-select--compact">
                          <span className="req-ghost-value">
                            {selectedPrefHallLabel}
                          </span>
                          <CaretTriangleIcon />
                          <select
                            aria-label="Preferred exam hall"
                            value={reqHall}
                            disabled={
                              reqCourseId === 'general' ||
                              reqType === 'Full Date Sheet Unlock'
                            }
                            onChange={(e) => setReqHall(e.target.value)}
                          >
                            <option value="">Keep current hall</option>
                            {EXAM_HALL_OPTIONS.map((h) => (
                              <option key={h.id} value={h.id}>
                                {h.label}
                              </option>
                            ))}
                          </select>
                        </div>
                      </div>
                    </div>
                  </div>
                </form>

                {/* YOUR REQUESTS Accordion List */}
                <div className="your-requests-block">
                  <h3>YOUR REQUESTS</h3>

                  {changeRequests.length === 0 ? (
                    <p className="queue-empty">
                      No change requests submitted yet.
                    </p>
                  ) : (
                    <div className="your-requests-list">
                      {changeRequests.map((req) => {
                        const isExpanded = expandedReqId === req.id;
                        const statusClass =
                          req.status === 'Approved'
                            ? 'req-status--approved'
                            : req.status === 'Rejected'
                              ? 'req-status--rejected'
                              : 'req-status--pending';
                        const queueTag = `#${String(req.queueNumber || 0).padStart(2, '0')}`;

                        return (
                          <section key={req.id} className="your-req-item">
                            <button
                              type="button"
                              className="your-req-trigger"
                              aria-expanded={isExpanded}
                              aria-controls={`req-panel-${req.id}`}
                              onClick={() =>
                                setExpandedReqId((prev) =>
                                  prev === req.id ? null : req.id,
                                )
                              }
                            >
                              <span className="your-req-title">
                                {req.courseTitle}
                              </span>
                              <CaretTriangleIcon expanded={isExpanded} />
                            </button>

                            <AnimatePresence initial={false}>
                              {isExpanded && (
                                <motion.div
                                  id={`req-panel-${req.id}`}
                                  className="course-row-drawer"
                                  initial={
                                    reduceMotion
                                      ? false
                                      : { height: 0, opacity: 0 }
                                  }
                                  animate={{ height: 'auto', opacity: 1 }}
                                  exit={
                                    reduceMotion
                                      ? undefined
                                      : { height: 0, opacity: 0 }
                                  }
                                  transition={{
                                    duration: 0.24,
                                    ease: [0.22, 1, 0.36, 1],
                                  }}
                                >
                                  <div className="your-req-drawer-body">
                                    <div className="your-req-badges">
                                      <span className="your-req-queue-tag">
                                        Queue {queueTag}
                                      </span>
                                      <span className="your-req-code">
                                        {req.courseCode}
                                      </span>
                                      <span className="your-req-type">
                                        {req.requestType}
                                      </span>
                                      <span
                                        className={`req-status-pill ${statusClass}`}
                                      >
                                        {req.status}
                                      </span>
                                    </div>

                                    {(req.currentSlotSummary ||
                                      req.requestedSlotSummary) && (
                                      <div className="queue-slot-diff">
                                        {req.currentSlotSummary && (
                                          <div>
                                            <span>CURRENT SLOT</span>
                                            <strong>
                                              {req.currentSlotSummary}
                                            </strong>
                                          </div>
                                        )}
                                        {req.requestedSlotSummary && (
                                          <div>
                                            <span>REQUESTED SLOT</span>
                                            <strong>
                                              {req.requestedSlotSummary}
                                            </strong>
                                          </div>
                                        )}
                                      </div>
                                    )}

                                    <p className="queue-detail-text">
                                      {req.details}
                                    </p>
                                    <div className="queue-detail-meta">
                                      <span>
                                        Submitted{' '}
                                        {formatQueueDate(req.submittedAt)}
                                      </span>
                                      {req.adminRemarks && (
                                        <span className="queue-admin-note">
                                          Admin Queue: {req.adminRemarks}
                                        </span>
                                      )}
                                    </div>
                                  </div>
                                </motion.div>
                              )}
                            </AnimatePresence>
                          </section>
                        );
                      })}
                    </div>
                  )}
                </div>

                {/* Bottom Action Links inside Burgundy Pane */}
                <div className="requests-left-footer">
                  <div role="status" className="footer-toast-area">
                    {toastMessage && (
                      <span className="dock-toast">{toastMessage}</span>
                    )}
                  </div>
                  <div className="req-text-actions">
                    <button
                      type="button"
                      className="btn-req-text"
                      onClick={handleSaveChangeRequestDraft}
                    >
                      Save Draft
                    </button>
                    <button
                      type="submit"
                      form="change-request-form"
                      className="btn-req-text btn-req-text--primary"
                    >
                      Submit Request
                    </button>
                  </div>
                </div>
              </div>
            </div>

            {/* Right 40% Warm Cream Editorial Poster Pane */}
            <aside className="requests-right">
              <GhostType
                as="h2"
                id="requests-heading"
                text={'Slot\nChange'}
                completions={REQUESTS_GHOST_COMPLETIONS}
                accentColor="#7d9d77"
                ghostOpacity={0.34}
                align="left"
                active={activePanel === 2}
              />

              <p className="requests-right-copy">
                Need to adjust a locked exam slot? Submit a change request below
                to enter the administrator approval queue in arrival order.
              </p>
            </aside>
          </div>
        </section>
      </main>

      {submitted && (
        <Popup
          title="Request submitted"
          onClose={() => confirmSubmission(null)}
        >
          <p>
            Request #{submitted} has been sent to the exam office. You’ll see
            the decision here.
          </p>
          <button onClick={() => confirmSubmission(null)}>Okay</button>
        </Popup>
      )}
      {decision && !submitted && (
        <Popup
          title={
            decision.record.status === 'Approved'
              ? 'Request accepted'
              : 'Request declined'
          }
          onClose={() => dismissDecision()}
        >
          <p>
            #{decision.record.id} · {decision.record.courseTitle}
          </p>
          <p>
            {decision.record.status === 'Approved'
              ? 'The exam office approved your request and unlocked your datesheet.'
              : 'The exam office declined this request.'}
          </p>
          {decision.record.adminRemarks && (
            <p>Admin remarks · {decision.record.adminRemarks}</p>
          )}
          <button
            onClick={() =>
              dismissDecision(decision.record.status === 'Approved')
            }
          >
            {decision.record.status === 'Approved' ? 'View datesheet' : 'Okay'}
          </button>
        </Popup>
      )}
      {/* Printable Official Datesheet View (shown only when printing) */}
      <section
        className="print-datesheet"
        aria-label="Printable Examination Datesheet"
      >
        <div className="print-datesheet-header">
          <div>
            <div className="print-brand">EXAMSLOT</div>
            <h1>
              {dateSheetLocked
                ? 'Examination admit card'
                : 'Draft examination datesheet'}
            </h1>
            {dateSheetLocked && (
              <QRCodeSVG
                size={108}
                value={
                  location.origin + '/?verify=' + state.dateSheet.referenceId
                }
              />
            )}
          </div>
          <div className="print-meta">
            <div>
              <strong>Student:</strong> {state.profile.name}
            </div>
            <div>
              <strong>Student ID:</strong> {state.profile.studentId}
            </div>
            <div>
              <strong>Branch:</strong>{' '}
              {branchLocked ? state.profile.branch : 'Pending'}
            </div>
            <div>
              <strong>Status:</strong>{' '}
              {dateSheetLocked
                ? `Locked (${state.dateSheet?.referenceId || 'Confirmed'})`
                : 'Draft'}
            </div>
          </div>
        </div>

        <table className="print-table">
          <thead>
            <tr>
              <th>Code</th>
              <th>Course</th>
              <th>Date</th>
              <th>Time</th>
              <th>Hall / seat</th>
              <th>Status</th>
            </tr>
          </thead>
          <tbody>
            {chronological(rows).map((r) => (
              <tr key={r.id}>
                <td>{r.code}</td>
                <td>{r.title}</td>
                <td>{DATE_OPTIONS_BY_ID[r.date]?.label || r.date}</td>
                <td>{TIME_OPTIONS_BY_ID[r.timeId]?.label || r.timeId}</td>
                <td>
                  {r.hall} / {r.seat || 'Auto'}
                </td>
                <td>
                  {r.status === 'done'
                    ? 'Confirmed'
                    : r.status === 'picked'
                      ? 'Selected'
                      : 'Unassigned'}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>
    </div>
  );
}
