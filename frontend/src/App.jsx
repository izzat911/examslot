import { useState } from 'react';
import { Navigate, Route, Routes } from 'react-router-dom';
import AuthPage from './AuthPage';
import Dashboard from './Dashboard';

const isStudentSession = s => Boolean(s && s.token && s.name && s.role === 'student');

const loadSession = () => {
  try {
    const parsed = JSON.parse(localStorage.getItem('session'));
    return isStudentSession(parsed) ? parsed : null;
  } catch {
    return null;
  }
};
const saveSession = s => {
  try {
    if (s) localStorage.setItem('session', JSON.stringify(s));
    else localStorage.removeItem('session');
  } catch {}
};

export default function App() {
  const [session, setSession] = useState(loadSession);
  const signIn = s => {
    if (!isStudentSession(s)) {
      saveSession(null);
      setSession(null);
      return;
    }
    saveSession(s);
    setSession(s);
  };
  const signOut = () => { saveSession(null); setSession(null); };
  const authedStudent = isStudentSession(session);

  return (
    <Routes>
      <Route path="/login" element={authedStudent ? <Navigate to="/dashboard" replace /> : <AuthPage key="login" mode="login" onSignIn={signIn} />} />
      <Route path="/signup" element={authedStudent ? <Navigate to="/dashboard" replace /> : <AuthPage key="signup" mode="signup" />} />
      <Route path="/dashboard" element={authedStudent ? <Dashboard session={session} onSignOut={signOut} /> : <Navigate to="/login" replace />} />
      <Route path="*" element={<Navigate to={authedStudent ? '/dashboard' : '/login'} replace />} />
    </Routes>
  );
}