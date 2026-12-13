import { useEffect, useRef, useState } from 'react';
import { api } from './services/api';
export function Recovery({ session, verified }) {
  const box = useRef(null);
  const [mail, enabled] = useState(false),
    [msg, say] = useState(''),
    [busy, working] = useState(false);
  useEffect(() => {
    fetch('/api/auth/options')
      .then((r) => r.json())
      .then((d) => enabled(d.mail))
      .catch(() => {});
  }, []);
  if (session && (!mail || verified)) return null;
  async function submit(e) {
    e.preventDefault();
    const form = e.currentTarget,
      values = Object.fromEntries(new FormData(form));
    const send = e.nativeEvent.submitter.value === 'send';
    if (send) {
      delete values.code;
      delete values.password;
    }
    if (!send && !values.code?.trim()) return say('Enter the one-time code.');
    working(true);
    try {
      await api(session || { token: '' }, 'auth/code', 'POST', {
        ...values,
        email: session?.email || values.email,
        purpose: session ? 'verify' : 'reset',
      });
      say(
        send
          ? 'If eligible, check your email. Codes expire in 15 minutes.'
          : session
            ? 'Email verified.'
            : 'Password saved. Close this window and sign in.',
      );
      if (!send) form.reset();
    } catch {
      say('Check your email address and code, or request a new code.');
    } finally {
      working(false);
    }
  }
  return (
    <>
      <button
        data-noflip
        type="button"
        className={session ? 'inspo-nav-btn' : 'flip-hint'}
        onClick={(e) => {
          e.stopPropagation();
          box.current.showModal();
        }}
      >
        {session ? 'Verify email' : 'Forgot password?'}
      </button>
      <dialog
        data-noflip
        ref={box}
        className="office account-dialog recovery"
        onClick={(e) => e.stopPropagation()}
      >
        <form onSubmit={submit}>
          <div className="line">
            <h2>{session ? 'Verify email' : 'Set a new password'}</h2>
            <button type="button" onClick={() => box.current.close()}>
              Close
            </button>
          </div>
          {!mail && (
            <p>
              Ask the exam office for a private one-time code. It expires after
              15 minutes.
            </p>
          )}
          {!session && (
            <input
              name="email"
              type="email"
              placeholder="Registered Gmail"
              required
            />
          )}
          {mail && (
            <button value="send" formNoValidate disabled={busy}>
              Email code
            </button>
          )}
          <p>
            <input name="code" required placeholder="One-time code" />
          </p>
          {!session && (
            <p>
              <input
                name="password"
                required
                type="password"
                autoComplete="new-password"
                minLength={8}
                placeholder="New password (8+ characters)"
              />
            </p>
          )}
          <button disabled={busy} value="confirm">
            Confirm
          </button>
          <p role="status">{msg}</p>
        </form>
      </dialog>
    </>
  );
}
