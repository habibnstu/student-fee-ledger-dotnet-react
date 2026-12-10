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
      <h1>Welcome</h1>
      <p>A system to manage student fees, payments and dues.</p>

      <div className="card">
        <h2>Server status</h2>
        {state.loading && <p>Checking…</p>}
        {!state.loading && !state.error && <p className="ok">The server and database are running normally.</p>}
        {state.error && (
          <>
            <p className="err">{state.error}</p>
            <button type="button" onClick={check}>
              Try again
            </button>
          </>
        )}
        <p className="muted">Backend: {API_BASE_URL}</p>
      </div>
    </section>
  );
}
