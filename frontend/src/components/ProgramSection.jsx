import { useCallback, useEffect, useRef, useState } from 'react';
import { api } from '../api.js';
import { useToast } from './Toast.jsx';
import { formatTaka, parseWholeNumber } from '../lib/format.js';
import { useSubmit } from '../lib/useSubmit.js';

const MAX_FEE = 10000000;
const FEE_HINT = `fee ০ থেকে ${new Intl.NumberFormat('bn-BD').format(MAX_FEE)} টাকার মধ্যে একটা পূর্ণ সংখ্যা হতে হবে।`;

// একটা course-এর সারি: বর্তমান fee দেখায়, "fee বদলান" চাপলে input আসে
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
      toast.success(`"${course.name}"-এর fee এখন ${formatTaka(fee)}। আগের ভর্তি হওয়া student-দের হিসাব বদলায়নি।`);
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
              aria-label={`${course.name}-এর নতুন fee`}
              disabled={saving}
            />
            <button type="submit" disabled={saving}>
              {saving ? 'সেভ হচ্ছে…' : 'সেভ'}
            </button>
            <button type="button" className="secondary" disabled={saving} onClick={() => setEditing(false)}>
              বাতিল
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
            fee বদলান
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
    if (!programName) return setFormError('Program-এর নাম লিখুন।');

    const payload = [];
    const seen = new Set();
    for (let i = 0; i < courses.length; i++) {
      const n = i + 1;
      const courseName = courses[i].name.trim();
      if (!courseName) return setFormError(`${n} নম্বর course-এর নাম লিখুন।`);
      if (seen.has(courseName.toLowerCase())) return setFormError(`"${courseName}" নামে দুইটা course দেওয়া যাবে না।`);
      seen.add(courseName.toLowerCase());
      const fee = parseWholeNumber(courses[i].fee);
      if (fee === null || fee > MAX_FEE) return setFormError(`${n} নম্বর course-এর ${FEE_HINT}`);
      payload.push({ name: courseName, fee });
    }

    try {
      const created = await api.post('/programs', { name: programName, courses: payload });
      toast.success(`"${created.name}" program তৈরি হয়েছে।`);
      setName('');
      setCourses([{ key: nextKey.current++, name: '', fee: '' }]);
      await onCreated();
    } catch (err) {
      setFormError(err.message);
    }
  });

  return (
    <form onSubmit={submit} noValidate>
      <label className="field">
        Program-এর নাম
        <input
          value={name}
          onChange={(e) => setName(e.target.value)}
          maxLength={150}
          placeholder="যেমন: Web Development - Spring 2027 Batch"
          disabled={submitting}
        />
      </label>

      <h3>Course ও fee</h3>
      {courses.map((c, i) => (
        <div className="form-row course-line" key={c.key}>
          <label>
            {i + 1} নম্বর course
            <input
              value={c.name}
              onChange={(e) => updateCourse(c.key, { name: e.target.value })}
              maxLength={150}
              placeholder="যেমন: Frontend"
              disabled={submitting}
            />
          </label>
          <label>
            Fee (টাকা)
            <input
              value={c.fee}
              onChange={(e) => updateCourse(c.key, { fee: e.target.value })}
              inputMode="numeric"
              placeholder="যেমন: 15000"
              disabled={submitting}
            />
          </label>
          <button
            type="button"
            className="secondary"
            onClick={() => removeCourse(c.key)}
            disabled={submitting || courses.length === 1}
          >
            সরান
          </button>
        </div>
      ))}

      <div className="form-actions">
        <button type="button" className="secondary" onClick={addCourse} disabled={submitting}>
          + আরেকটা course
        </button>
        <button type="submit" disabled={submitting}>
          {submitting ? 'তৈরি হচ্ছে…' : 'Program তৈরি করুন'}
        </button>
      </div>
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
      <h2>Program ও Course</h2>
      <NewProgramForm onCreated={load} />

      <h3>সব program</h3>
      <p className="muted">Course-এর fee বদলালে শুধু নতুন ভর্তির উপর প্রভাব পড়ে; আগে ভর্তি হওয়া student-দের fee, discount, payable ও due অপরিবর্তিত থাকে।</p>
      {loading && programs.length === 0 && <p>আনা হচ্ছে…</p>}
      {error && (
        <p className="err">
          {error}{' '}
          <button type="button" className="link-btn" onClick={load}>
            আবার চেষ্টা করুন
          </button>
        </p>
      )}
      {!loading && !error && programs.length === 0 && <p className="muted">এখনো কোনো program নেই। উপরের form থেকে তৈরি করুন।</p>}
      {programs.map((p) => (
        <div className="program" key={p.programId}>
          <h4>{p.name}</h4>
          <table className="table">
            <thead>
              <tr>
                <th>Course</th>
                <th>বর্তমান fee</th>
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
