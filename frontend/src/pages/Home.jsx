import { useCallback, useEffect, useState } from 'react';
import { api, API_BASE_URL } from '../api.js';

export default function Home() {
  const [state, setState] = useState({ loading: true, error: null });

  const check = useCallback(async () => {
    setState({ loading: true, error: null });
    try {
      await api.get('/health');
      setState({ loading: false, error: null });
    } catch (e) {
      setState({ loading: false, error: e.message });
    }
  }, []);

  useEffect(() => {
    check();
  }, [check]);

  return (
    <section>
      <h1>স্বাগতম</h1>
      <p>Student-এর fee ও due হিসাবের system। বাকি পাতাগুলো ধাপে ধাপে যোগ হবে।</p>

      <div className="card">
        <h2>সার্ভারের অবস্থা</h2>
        {state.loading && <p>পরীক্ষা করা হচ্ছে…</p>}
        {!state.loading && !state.error && <p className="ok">সার্ভার ও database ঠিকভাবে চলছে।</p>}
        {state.error && (
          <>
            <p className="err">{state.error}</p>
            <button type="button" onClick={check}>
              আবার চেষ্টা করুন
            </button>
          </>
        )}
        <p className="muted">Backend: {API_BASE_URL}</p>
      </div>
    </section>
  );
}
