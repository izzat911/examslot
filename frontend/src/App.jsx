import { useState } from 'react';
import { Navigate, Route, Routes } from 'react-router-dom';
import AuthPage from './AuthPage';
import Dashboard from './Dashboard';

const loadSession = () => {
  try { return JSON.parse(localStorage.getItem('session')); } catch { return null; }
};
const saveSession = s => {
  try {
    if (s) localStorage.setItem('session', JSON.stringify(s));
    else localStorage.removeItem('session');
  } catch {}
};

export default function App() {
  const [session, setSession] = useState(loadSession);
  const signIn = s => { saveSession(s); setSession(s); };
  const signOut = () => { saveSession(null); setSession(null); };

  return (
    <Routes>
      <Route path="/login" element={session ? <Navigate to="/dashboard" replace /> : <AuthPage key="login" mode="login" onSignIn={signIn} />} />
      <Route path="/signup" element={session ? <Navigate to="/dashboard" replace /> : <AuthPage key="signup" mode="signup" />} />
      <Route path="/dashboard" element={session ? <Dashboard session={session} onSignOut={signOut} /> : <Navigate to="/login" replace />} />
      <Route path="*" element={<Navigate to={session ? '/dashboard' : '/login'} replace />} />
    </Routes>
  );
}