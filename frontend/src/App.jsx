import Queue from './Queue';
import { useEffect, useState } from 'react';
import { Navigate, Route, Routes } from 'react-router-dom';
import AuthPage from './AuthPage';
import Dashboard from './Dashboard';

const card = new URLSearchParams(location.search).get('verify');
if (card && /^[a-f0-9]{32}$/i.test(card))
  sessionStorage.setItem('checkCard', card);
const isSession = (s) =>
  Boolean(s && s.token && s.name && ['student', 'admin'].includes(s.role));

const loadSession = () => {
  try {
    const parsed = JSON.parse(localStorage.getItem('session'));
    if (!isSession(parsed)) return null;
    const claims = JSON.parse(
      atob(parsed.token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')),
    );
    return claims.exp * 1000 > Date.now() ? parsed : null;
  } catch {
    return null;
  }
};
const saveSession = (s) => {
  try {
    if (s) localStorage.setItem('session', JSON.stringify(s));
    else localStorage.removeItem('session');
  } catch {}
};

export default function App() {
  const [session, setSession] = useState(loadSession);
  const signIn = (s) => {
    if (!isSession(s)) {
      saveSession(null);
      setSession(null);
      return;
    }
    saveSession(s);
    setSession(s);
  };
  const signOut = () => {
    saveSession(null);
    setSession(null);
  };
  useEffect(() => {
    if (!session) return;
    const payload = JSON.parse(
      atob(session.token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')),
    );
    const timer = setTimeout(
      signOut,
      Math.max(0, payload.exp * 1000 - Date.now()),
    );
    return () => clearTimeout(timer);
  }, [session]);
  const authenticated = isSession(session);

  return (
    <Routes>
      <Route
        path="/login"
        element={
          authenticated ? (
            <Navigate to="/dashboard" replace />
          ) : (
            <AuthPage key="login" mode="login" onSignIn={signIn} />
          )
        }
      />
      <Route
        path="/signup"
        element={
          authenticated ? (
            <Navigate to="/dashboard" replace />
          ) : (
            <AuthPage key="signup" mode="signup" />
          )
        }
      />
      <Route
        path="/dashboard"
        element={
          authenticated ? (
            session.role === 'admin' ? (
              <Queue session={session} onSignOut={signOut} />
            ) : (
              <Dashboard session={session} onSignOut={signOut} />
            )
          ) : (
            <Navigate to="/login" replace />
          )
        }
      />
      <Route
        path="*"
        element={
          <Navigate to={authenticated ? '/dashboard' : '/login'} replace />
        }
      />
    </Routes>
  );
}
