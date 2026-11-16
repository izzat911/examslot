export default function Dashboard({ session, onSignOut }) {
  const admin = session.role === 'admin';
  return (
    <div className="dash-page">
      <header className="topbar">
        <span className="topbar-title">EXAMSLOT</span>
        <div className="topbar-user">
          <span>{session.name}</span>
          <span className="badge">{admin ? 'Administrator' : 'Student'}</span>
          <button type="button" onClick={onSignOut}>Sign out</button>
        </div>
      </header>
      <main className="dash-main">
        <h2>Welcome, {session.name}</h2>
        <p>{admin ? 'Exam slot management will appear here.' : 'Your exam slots will appear here.'}</p>
      </main>
    </div>
  );
}