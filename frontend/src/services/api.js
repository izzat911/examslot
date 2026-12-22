export async function api(session, path, method = 'GET', body) {
  const headers = { 'Content-Type': 'application/json' };
  if (session?.token) headers.Authorization = 'Bearer ' + session.token;
  const r = await fetch('/api/' + path, {
    method,
    headers,
    body: JSON.stringify(body),
    cache: 'no-store',
  });
  const text = await r.text();
  let result;
  try {
    result = text ? JSON.parse(text) : null;
  } catch {
    throw Error('Cannot reach the ExamSlot API. Check the server connection.');
  }
  if (!r.ok)
    throw Error(
      result?.error ||
        {
          401: 'Session expired. Sign in again.',
          403: 'Access denied.',
          409: 'Data changed. Refresh before continuing.',
          422: 'Check your selections.',
        }[r.status] ||
        'Request failed (' + r.status + '). Check your selections.',
    );
  return result;
}
