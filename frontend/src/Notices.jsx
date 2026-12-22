import { useEffect, useState, useRef } from 'react';
import { api } from './services/api';
import './Office.css';

export default function Notices({ session, visit, onFeed }) {
  const listener = useRef(onFeed);
  listener.current = onFeed;
  const [feed, setFeed] = useState([]),
    [open, toggle] = useState(false),
    [filter, choose] = useState('All'),
    [error, warn] = useState('');
  async function refresh() {
    try {
      const items = await api(session, 'notices');
      setFeed(items);
      await listener.current?.(items);
      warn('');
    } catch (e) {
      warn(e.message);
    }
  }
  useEffect(() => {
    refresh();
    const timer = setInterval(refresh, 2500);
    function close(e) {
      if (
        e.key === 'Escape' ||
        (e.type === 'pointerdown' && !e.target.closest('.notice-area'))
      )
        toggle(false);
    }
    document.addEventListener('keydown', close);
    document.addEventListener('pointerdown', close);
    return () => {
      clearInterval(timer);
      document.removeEventListener('keydown', close);
      document.removeEventListener('pointerdown', close);
    };
  }, [session]);
  async function read(id, kind) {
    try {
      await api(session, 'notices/' + id, 'POST');
      await refresh();
      if (kind) {
        toggle(false);
        visit(kind);
      }
    } catch (e) {
      warn(e.message);
    }
  }
  const unread = feed.filter((x) => !x.seen).length;
  const visible = feed.filter(
    (x) =>
      filter === 'All' || filter === x.kind || (filter === 'Unread' && !x.seen),
  );
  return (
    <div className="notice-area">
      <button
        className="inspo-nav-btn bell"
        aria-label={'Notifications, ' + unread + ' unread'}
        aria-expanded={open}
        onClick={() => toggle(!open)}
      >
        <svg
          width="20"
          height="20"
          viewBox="0 0 24 24"
          fill="none"
          stroke="currentColor"
          strokeWidth="1.7"
          strokeLinecap="round"
        >
          <path d="M5 10a7 7 0 0 1 14 0c0 5 2 5 2 7H3c0-2 2-2 2-7M10 20q2 3 4 0" />
        </svg>
        {!!unread && <b>{unread}</b>}
      </button>
      {open && (
        <section className="office inbox" onWheel={(e) => e.stopPropagation()}>
          <div className="line">
            <h2>Notifications</h2>
            <button onClick={() => toggle(false)}>Close</button>
          </div>
          <div className="line">
            <select
              aria-label="Filter notifications"
              value={filter}
              onChange={(e) => choose(e.target.value)}
            >
              {['All', 'Unread', ...new Set(feed.map((x) => x.kind))].map(
                (x) => (
                  <option key={x}>{x}</option>
                ),
              )}
            </select>
            <button disabled={!unread} onClick={() => read(0)}>
              Mark all as read
            </button>
          </div>
          {error || (!visible.length && <p>No notifications here yet.</p>)}
          {visible.map((x) => (
            <button
              key={x.id}
              className="notice"
              onClick={() => read(x.id, x.kind)}
            >
              <small>
                {!x.seen ? '● ' : ''}
                {x.kind} · {new Date(x.created).toLocaleString()}
              </small>
              {x.body}
            </button>
          ))}
        </section>
      )}
    </div>
  );
}
