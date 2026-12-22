import Papa from 'papaparse';
import { useEffect, useState } from 'react';
import { api } from './services/api';
export function Verify({ session }) {
  const [result, set] = useState(null),
    [msg, say] = useState('');
  const initial = sessionStorage.getItem('checkCard') || '';
  async function check(id) {
    set(null);
    say('');
    if (!/^[a-f0-9]{32}$/i.test(id))
      return say('Enter a 32-character reference.');
    try {
      const record = await api(session, 'admin/verify/' + id);
      if (record) set(record);
      else say('No active datesheet.');
    } catch (e) {
      say(e.message);
    }
  }
  useEffect(() => {
    if (initial) {
      sessionStorage.removeItem('checkCard');
      check(initial);
    }
  }, []);
  return (
    <section className="panel">
      <form
        className="line"
        onSubmit={(e) => {
          e.preventDefault();
          check(e.target.elements.code.value.trim());
        }}
      >
        <input
          name="code"
          placeholder="Admit card reference"
          defaultValue={initial}
          size="36"
        />
        <button>Verify card</button>
      </form>
      <p>{msg}</p>
      {result && (
        <>
          <h2>Valid · {result.student}</h2>
          <p>{result.id}</p>
          {result.rows.map((x) => (
            <p key={x.id}>
              {x.code} · {x.date} · {x.timeId} · {x.hall} · Seat {x.seat}
            </p>
          ))}
        </>
      )}
    </section>
  );
}
export function Import({ data, run, save, students }) {
  const [msg, say] = useState('');
  async function upload(file) {
    if (!file || file.size > 200000) return say('Select a CSV under 200 KB.');
    const parsed = Papa.parse(await file.text(), {
      header: true,
      skipEmptyLines: 'greedy',
    });
    if (parsed.errors.length || !parsed.data.length)
      return say('Check your CSV format.');
    try {
      if (students) {
        const list = parsed.data.map((x) => ({
          name: x.name.trim(),
          studentId: x.studentId.trim().toUpperCase(),
          department: x.department.trim(),
          email: x.email.trim().toLowerCase(),
        }));
        if (list.length > 100) return say('Limit imports to 100 students.');
        if (confirm('Create ' + list.length + ' student accounts?'))
          await run('import', list);
      } else {
        const courses = parsed.data.map((x) => ({
          code: x.code.trim().toUpperCase(),
          title: x.title.trim(),
          id: crypto.randomUUID(),
          date: data.dates[0],
          timeId: data.times[0],
          hall: data.halls[0].id,
          status: 'none',
        }));
        const all = [...data.courses, ...courses];
        if (new Set(all.map((c) => c.code)).size !== all.length)
          return say('Duplicate course codes.');
        if (
          confirm('Add ' + courses.length + ' courses to the shared catalog?')
        )
          await save({ ...data, courses: all });
      }
    } catch {
      say('Check the CSV column names.');
    }
  }
  return (
    <details className="panel">
      <summary>Import CSV</summary>
      <p>
        Required headers ·{' '}
        {students ? 'name,studentId,department,email' : 'code,title'}
      </p>
      {students && (
        <p>
          New students set passwords via recovery. Give each verified student
          their code privately.
        </p>
      )}
      <input
        type="file"
        accept=".csv"
        onChange={(e) => {
          say('');
          upload(e.target.files[0]);
          e.target.value = '';
        }}
      />
      <p>{msg}</p>
    </details>
  );
}
export function Issue({ student, session }) {
  const [code, set] = useState('');
  return (
    <>
      <button
        onClick={async () => {
          if (
            confirm(
              'Verified the identity of ' +
                student.name +
                '? This replaces any existing recovery code.',
            )
          )
            try {
              set(
                (await api(session, 'admin/recovery/' + student.id, 'POST', {}))
                  .code,
              );
            } catch (e) {
              set(e.message);
            }
        }}
      >
        Issue recovery code
      </button>
      {code && <code>{code}</code>}
    </>
  );
}
