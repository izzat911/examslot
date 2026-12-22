import { Recovery } from './Recovery';
import { useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import FlipCard from './FlipCard';
import MaskedHeading from './MaskedHeading';
import { loginUser, registerUser } from './services/authService';

const GMAIL = /^[^\s@]+@gmail\.com$/i;
const EMPTY = {
  name: '',
  studentId: '',
  department: '',
  email: '',
  password: '',
  confirm: '',
  adminCode: '',
};
const LINES = {
  student: 'Find your slot. Ace your exam.',
  admin: 'Plan the slots. Keep exams running smoothly.',
};

function strength(pw) {
  if (!pw) return null;
  if (pw.length < 8) return { ok: false, text: 'Use at least 8 characters' };
  const extras = [
    /[a-z]/.test(pw) && /[A-Z]/.test(pw),
    /\d/.test(pw),
    /[^A-Za-z0-9]/.test(pw),
    pw.length >= 12,
  ].filter(Boolean).length;
  return {
    ok: true,
    text:
      extras <= 1
        ? 'Strength: fair'
        : extras === 2
          ? 'Strength: good'
          : 'Strength: strong',
  };
}

const Svg = ({ size = 18, sw = 1.8, children }) => (
  <svg
    width={size}
    height={size}
    viewBox="0 0 24 24"
    fill="none"
    stroke="currentColor"
    strokeWidth={sw}
    strokeLinecap="round"
    strokeLinejoin="round"
    aria-hidden="true"
  >
    {children}
  </svg>
);

const ICONS = {
  mail: (
    <>
      <rect x="3" y="5" width="18" height="14" rx="2" />
      <path d="m3 7 9 6 9-6" />
    </>
  ),
  lock: (
    <>
      <rect x="4" y="11" width="16" height="10" rx="2" />
      <path d="M8 11V8a4 4 0 0 1 8 0v3" />
    </>
  ),
  user: (
    <>
      <circle cx="12" cy="8" r="4" />
      <path d="M4 21a8 8 0 0 1 16 0" />
    </>
  ),
  id: (
    <>
      <rect x="3" y="5" width="18" height="14" rx="2" />
      <circle cx="9" cy="11" r="2" />
      <path d="M6 16c.6-1.6 1.8-2.4 3-2.4s2.4.8 3 2.4M15 10h3M15 14h3" />
    </>
  ),
  building: <path d="M4 21V7l8-4 8 4v14M9 21v-6h6v6M9 10h.01M15 10h.01" />,
  key: (
    <>
      <circle cx="8" cy="15" r="4" />
      <path d="m11 12 9-9M16 7l3 3M14 9l2 2" />
    </>
  ),
};

const Eye = () => (
  <Svg size={20} sw={2}>
    <path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z" />
    <circle cx="12" cy="12" r="3" />
  </Svg>
);
const EyeOff = () => (
  <Svg size={20} sw={2}>
    <path d="M17.9 17.9A10.1 10.1 0 0 1 12 19c-6.4 0-10-7-10-7a17.6 17.6 0 0 1 4.1-5M9.9 5.2A9.7 9.7 0 0 1 12 5c6.4 0 10 7 10 7a17.7 17.7 0 0 1-2.1 3.1" />
    <path d="M9.9 9.9a3 3 0 0 0 4.2 4.2M2 2l20 20" />
  </Svg>
);

const Logo = () => (
  <span className="logo" aria-hidden="true">
    <Svg size={30} sw={1.6}>
      <path d="M2 9 12 4l10 5-10 5z" />
      <path d="M6 11.5V16c0 1.4 2.7 3 6 3s6-1.6 6-3v-4.5" />
      <path d="M22 9v6" />
    </Svg>
  </span>
);

function Field({ id, label, icon, hint, password, ...props }) {
  const [show, setShow] = useState(false);
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <div className="pw">
        {icon && (
          <span className="ico">
            <Svg>{ICONS[icon]}</Svg>
          </span>
        )}
        <input
          id={id}
          className={icon ? 'has-ico' : ''}
          {...props}
          type={password ? (show ? 'text' : 'password') : props.type}
        />
        {password && (
          <button
            type="button"
            className="eye"
            onClick={() => setShow(!show)}
            aria-label={show ? 'Hide' : 'Show'}
            aria-pressed={show}
          >
            {show ? <EyeOff /> : <Eye />}
          </button>
        )}
      </div>
      {hint && (
        <span className={`hint ${hint.ok ? 'good' : 'bad'}`}>{hint.text}</span>
      )}
    </div>
  );
}

function AuthFace({
  role,
  signup,
  initialEmail,
  notice,
  onFlip,
  onDone,
  onFail,
}) {
  const admin = role === 'admin';
  const [f, setF] = useState({ ...EMPTY, email: initialEmail || '' });
  const [msg, setMsg] = useState(null);
  const [busy, setBusy] = useState(false);
  const set = (k) => (e) => setF({ ...f, [k]: e.target.value });

  const emailHint = f.email
    ? GMAIL.test(f.email.trim())
      ? { ok: true, text: 'Gmail looks good' }
      : { ok: false, text: 'Use name@gmail.com' }
    : null;
  const pwHint = signup ? strength(f.password) : null;
  const matchHint =
    signup && f.confirm
      ? f.confirm === f.password
        ? { ok: true, text: 'Passwords match' }
        : { ok: false, text: 'Passwords differ' }
      : null;

  const submit = async (e) => {
    e.preventDefault();
    setMsg(null);
    if (!GMAIL.test(f.email.trim()))
      return setMsg('Use your Gmail address, like name@gmail.com.');
    if (signup && f.password.length < 8)
      return setMsg('Password must be at least 8 characters.');
    if (signup && f.password !== f.confirm)
      return setMsg('The two passwords don’t match.');

    setBusy(true);
    const res = signup
      ? await registerUser({
          role,
          name: f.name.trim(),
          studentId: f.studentId.trim(),
          department: f.department.trim(),
          email: f.email.trim(),
          password: f.password,
          adminCode: f.adminCode,
        })
      : await loginUser({ email: f.email.trim(), password: f.password, role });
    setBusy(false);

    if (res.ok) {
      onDone(res.data, f.email.trim(), role);
    } else {
      setMsg(res.error);
      if (!signup) onFail?.();
    }
  };

  const p = `${role}-${signup ? 'up' : 'in'}`;
  let title, sub;
  if (signup) {
    title = admin ? 'Administrator registration' : 'Student registration';
    sub = admin
      ? 'An access code from the examinations office is required.'
      : 'Use your Gmail and your student details.';
  } else {
    title = admin ? 'Administrator sign in' : 'Student sign in';
    sub = admin
      ? 'Manage exam slots and sessions.'
      : 'Sign in to book and view your exam slots.';
  }

  return (
    <div className={`face ${admin ? 'face--admin' : 'face--student'}`}>
      <Logo />
      <nav className="tabs" aria-label="Sign in or sign up">
        <Link
          to="/login"
          state={{ role }}
          className={!signup ? 'on' : ''}
          aria-current={!signup ? 'page' : undefined}
        >
          Sign In
        </Link>
        <Link
          to="/signup"
          state={{ role }}
          className={signup ? 'on' : ''}
          aria-current={signup ? 'page' : undefined}
        >
          Sign Up
        </Link>
      </nav>
      <h2>{title}</h2>
      <p className="sub">{sub}</p>
      {notice && <p className="notice">{notice}</p>}
      <form onSubmit={submit} data-noflip>
        {signup && (
          <Field
            id={`${p}-name`}
            label="Full name"
            icon="user"
            value={f.name}
            onChange={set('name')}
            autoComplete="name"
            required
          />
        )}
        {signup && !admin && (
          <div className="row">
            <Field
              id={`${p}-sid`}
              label="Student ID"
              icon="id"
              value={f.studentId}
              onChange={set('studentId')}
              required
            />
            <Field
              id={`${p}-dept`}
              label="Department"
              icon="building"
              value={f.department}
              onChange={set('department')}
              required
            />
          </div>
        )}
        {signup && admin && (
          <div className="row">
            <Field
              id={`${p}-dept`}
              label="Department / office"
              icon="building"
              value={f.department}
              onChange={set('department')}
              required
            />
            <Field
              id={`${p}-code`}
              label="Access code"
              icon="key"
              password
              value={f.adminCode}
              onChange={set('adminCode')}
              autoComplete="off"
              required
            />
          </div>
        )}
        <Field
          id={`${p}-email`}
          label="Gmail"
          icon="mail"
          type="email"
          placeholder="name@gmail.com"
          value={f.email}
          onChange={set('email')}
          autoComplete="email"
          hint={emailHint}
          required
        />
        {signup ? (
          <div className="row">
            <Field
              id={`${p}-pw`}
              label="Password"
              icon="lock"
              password
              value={f.password}
              onChange={set('password')}
              autoComplete="new-password"
              hint={pwHint}
              required
            />
            <Field
              id={`${p}-pw2`}
              label="Confirm"
              icon="lock"
              password
              value={f.confirm}
              onChange={set('confirm')}
              autoComplete="new-password"
              hint={matchHint}
              required
            />
          </div>
        ) : (
          <Field
            id={`${p}-pw`}
            label="Password"
            icon="lock"
            password
            value={f.password}
            onChange={set('password')}
            autoComplete="current-password"
            required
          />
        )}
        <button
          type="submit"
          className="primary"
          disabled={busy}
          aria-busy={busy}
        >
          {busy ? (
            <>
              <span className="spinner" aria-hidden="true" />
              {signup ? 'Creating account…' : 'Signing in…'}
            </>
          ) : signup ? (
            'Create account'
          ) : (
            'Sign in'
          )}
        </button>
      </form>
      <p className={`msg ${msg ? 'err' : ''}`} role="status">
        {msg}
      </p>
      <div className="face-foot">
        {!signup && <Recovery />}
        <button type="button" className="flip-hint" onClick={onFlip}>
          ↻ Switch to {admin ? 'Student' : 'Administrator'}
        </button>
      </div>
    </div>
  );
}

export default function AuthPage({ mode, onSignIn }) {
  const signup = mode === 'signup';
  const navigate = useNavigate();
  const { state } = useLocation();
  const [role, setRole] = useState(
    state?.role === 'admin' || (!signup && sessionStorage.getItem('checkCard'))
      ? 'admin'
      : 'student',
  );
  const [shaking, setShaking] = useState(false);
  const flip = () => setRole((r) => (r === 'admin' ? 'student' : 'admin'));
  const fail = () => {
    setShaking(true);
    setTimeout(() => setShaking(false), 550);
  };
  const emailFor = (r) =>
    state?.registered && state.role === r ? state.email : '';
  const notice =
    !signup && state?.registered
      ? 'Account created. Sign in with the same Gmail and password.'
      : null;

  const done = (data, email, r) => {
    if (signup) {
      navigate('/login', { state: { registered: true, role: r, email } });
    } else {
      onSignIn({
        name: data.name,
        role: data.role,
        token: data.token,
        email: data.email || email,
        studentId: data.studentId,
      });
      navigate('/dashboard', { replace: true });
    }
  };

  return (
    <div className="stage">
      <header className="brand">
        <h1>EXAMSLOT</h1>
        <div className="hero" key={role}>
          <MaskedHeading
            text={LINES[role]}
            src="/heading-fill.svg"
            reveal="rise"
            trigger="mount"
            align="left"
            weight={700}
            tracking={-0.035}
            lineHeight={0.98}
            textScale={0.088}
            fillScale={1.3}
            parallax={30}
            drift={14}
            outline
            outlineColor="rgba(255, 255, 255, 0.55)"
            outlineWidth={1.5}
          />
          <p className="hero-sub">Book your seat in a few clicks.</p>
        </div>
      </header>
      <FlipCard
        className={shaking ? 'shake' : ''}
        front={
          <AuthFace
            key={`student-${mode}`}
            role="student"
            signup={signup}
            initialEmail={emailFor('student')}
            notice={notice}
            onFlip={flip}
            onDone={done}
            onFail={fail}
          />
        }
        back={
          <AuthFace
            key={`admin-${mode}`}
            role="admin"
            signup={signup}
            initialEmail={emailFor('admin')}
            notice={notice}
            onFlip={flip}
            onDone={done}
            onFail={fail}
          />
        }
        flipped={role === 'admin'}
        onFlipChange={(isAdmin) => setRole(isAdmin ? 'admin' : 'student')}
        flipOnClick
        draggable={false}
        tilt={false}
        glare={false}
        hoverScale={1}
        perspective={1300}
        width={440}
        height={signup ? 780 : 620}
        radius={24}
        background="transparent"
        shadow={false}
        ariaLabel={signup ? 'Register' : 'Sign in'}
      />
    </div>
  );
}
