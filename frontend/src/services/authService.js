import { api } from './api.js';
async function authenticate(path, body) {
  try {
    return { ok: true, data: await api(null, 'auth/' + path, 'POST', body) };
  } catch (error) {
    return { ok: false, error: error.message };
  }
}
export const loginUser = (body) => authenticate('login', body);
export const registerUser = ({
  role,
  adminCode,
  name,
  email,
  password,
  department,
  studentId,
}) =>
  role === 'admin'
    ? authenticate('register-admin', { name, email, password, department, adminCode })
    : authenticate('register', { name, email, password, department, studentId });
