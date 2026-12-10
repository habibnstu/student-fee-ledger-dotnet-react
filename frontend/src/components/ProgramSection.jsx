import { useCallback, useEffect, useRef, useState } from 'react';
import { api } from '../api.js';
import Icon from './Icon.jsx';
import { useToast } from './Toast.jsx';
import { formatTaka, parseWholeNumber } from '../lib/format.js';
import { useSubmit } from '../lib/useSubmit.js';

const MAX_FEE = 10000000;
const FEE_HINT = `The fee must be a whole number between 0 and ${new Intl.NumberFormat('en-US').format(MAX_FEE)}.`;

// একটা course-এর সারি: বর্তমান fee দেখায়, "Change fee" চাপলে input আসে
function CourseRow({ course, onChanged }) {
  const toast = useToast();
  const [editing, setEditing] = useState(false);
  const [value, setValue] = useState('');
  const [error, setError] = useState(null);

  const [save, saving] = useSubmit(async (e) => {
    e.preventDefault();
    setError(null);
    const fee = parseWholeNumber(value);
    if (fee === null || fee > MAX_FEE) return setError(FEE_HINT);
    if (fee === course.fee) {
      setEditing(false);
      return;
    }
    try {
      await api.patch(`/courses/${course.courseId}`, { fee });
      toast.success(`The fee for "${course.name}" is now ${formatTaka(fee)}. Students admitted earlier are not affected.`);
      setEditing(false);
      await onChanged();
    } catch (err) {
      setError(err.message);
    }
  });

  return (
    <tr>
      <td>{course.name}</td>
      <td>
        {editing ? (
          <form onSubmit={save} className="inline-form" noValidate>
            <input
              value={value}
              onChange={(e) => setValue(e.target.value)}
              inputMode="numeric"
              autoFocus
              aria-label={`New fee for ${course.name}`}
              disabled={saving}
            />
            <button type="submit" disabled={saving}>
              <Icon name="check" size={16} />
              {saving ? 'Saving…' : 'Save'}
            </button>
            <button type="button" className="secondary" disabled={saving} onClick={() => setEditing(false)}>
              <Icon name="x" size={16} />
              Cancel
            </button>
            {error && (
              <span className="err" role="alert">
                {error}
              </span>
            )}
          </form>
        ) : (
          formatTaka(course.fee)
        )}
      </td>
      <td>
        {!editing && (
          <button
            type="button"
            className="secondary"
            onClick={() => {
              setValue(String(course.fee));
              setError(null);
              setEditing(true);
            }}
          >
            Change fee
          </button>
        )}
      </td>
    </tr>
  );
}

function NewProgramForm({ onCreated }) {
  const toast = useToast();
  const nextKey = useRef(2);
  const [name, setName] = useState('');
  const [courses, setCourses] = useState([{ key: 1, name: '', fee: '' }]);
  const [formError, setFormError] = useState(null);

  const updateCourse = (key, patch) => setCourses((list) => list.map((c) => (c.key === key ? { ...c, ...patch } : c)));
  const addCourse = () => setCourses((list) => [...list, { key: nextKey.current++, name: '', fee: '' }]);
  const removeCourse = (key) => setCourses((list) => (list.length > 1 ? list.filter((c) => c.key !== key) : list));

  const [submit, submitting] = useSubmit(async (e) => {
    e.preventDefault();
    setFormError(null);

    const programName = name.trim();
    if (!programName) return setFormError('Enter the program name.');

    const payload = [];
    const seen = new Set();
    for (let i = 0; i < courses.length; i++) {
      const n = i + 1;
      const courseName = courses[i].name.trim();
      if (!courseName) return setFormError(`Enter a name for course ${n}.`);
      if (seen.has(courseName.toLowerCase())) return setFormError(`Two courses cannot have the same name "${courseName}".`);
      seen.add(courseName.toLowerCase());
      const fee = parseWholeNumber(courses[i].fee);
      if (fee === null || fee > MAX_FEE) return setFormError(`Course ${n}: ${FEE_HINT}`);
      payload.push({ name: courseName, fee });
    }

    try {
      const created = await api.post('/programs', { name: programName, courses: payload });
      toast.success(`Program "${created.name}" was created.`);
      setName('');
      setCourses([{ key: nextKey.current++, name: '', fee: '' }]);
      await onCreated();
    } catch (err) {
      setFormError(err.message);
    }
  });

  return (
    <form onSubmit={submit} noValidate>
      <div className="form-row inline-actions">
      <label className="field">
        Program name
        <input
          value={name}
          onChange={(e) => setName(e.target.value)}
          maxLength={150}
          placeholder="e.g. Web Development - Spring 2027 Batch"
          disabled={submitting}
        />
      </label>
        <button type="submit" disabled={submitting}>
          <Icon name="plus" size={16} />
          {submitting ? 'Creating…' : 'Create program'}
        </button>
      </div>

      <h3>Courses and fees</h3>
      {courses.map((c, i) => (
        <div className="form-row course-line" key={c.key}>
          <label>
            Course {i + 1}
            <input
              value={c.name}
              onChange={(e) => updateCourse(c.key, { name: e.target.value })}
              maxLength={150}
              placeholder="e.g. Frontend"
              disabled={submitting}
            />
          </label>
          <label>
            Fee (BDT)
            <input
              value={c.fee}
              onChange={(e) => updateCourse(c.key, { fee: e.target.value })}
              inputMode="numeric"
              placeholder="e.g. 15000"
              disabled={submitting}
            />
          </label>
          <button
            type="button"
            className="secondary"
            onClick={() => removeCourse(c.key)}
            disabled={submitting || courses.length === 1}
          >
            Remove
          </button>
          {i === courses.length - 1 && (
            <button type="button" className="secondary" onClick={addCourse} disabled={submitting}>
              <Icon name="plus" size={16} />
              Add another course
            </button>
          )}
        </div>
      ))}

      {formError && (
        <p className="err" role="alert">
          {formError}
        </p>
      )}
    </form>
  );
}

export default function ProgramSection() {
  const [programs, setPrograms] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      setPrograms(await api.get('/programs'));
    } catch (e) {
      setError(e.message);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);

  return (
    <div className="card">
      <h2>Programs and Courses</h2>
      <NewProgramForm onCreated={load} />

      <h3>All programs</h3>
      <p className="muted">Changing a course fee only affects new admissions; the fee, discount, payable and due of students admitted earlier stay unchanged.</p>
      {loading && programs.length === 0 && <p>Loading…</p>}
      {error && (
        <p className="err">
          {error}{' '}
          <button type="button" className="link-btn" onClick={load}>
            Try again
          </button>
        </p>
      )}
      {!loading && !error && programs.length === 0 && <p className="muted">No programs yet. Create one using the form above.</p>}
      {programs.map((p) => (
        <div className="program" key={p.programId}>
          <h4>{p.name}</h4>
          <table className="table">
            <thead>
              <tr>
                <th>Course</th>
                <th>Current fee</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {p.courses.map((c) => (
                <CourseRow key={c.courseId} course={c} onChanged={load} />
              ))}
            </tbody>
          </table>
        </div>
      ))}
    </div>
  );
}
