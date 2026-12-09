import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import { api } from '../api.js';

const BranchContext = createContext(null);
const STORAGE_KEY = 'feeledger.branchId';

export function useBranch() {
  const ctx = useContext(BranchContext);
  if (!ctx) throw new Error('useBranch BranchProvider-এর ভেতরে ব্যবহার করতে হবে');
  return ctx;
}

// Cashier-এর নিজের branch। সব payment এই branch-এর নামে হবে। Login নেই, তাই নির্বাচন browser-এ মনে রাখা হয়।
export function BranchProvider({ children }) {
  const [branches, setBranches] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);
  const [selectedId, setSelectedId] = useState(() => localStorage.getItem(STORAGE_KEY) || '');

  const reload = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const list = await api.get('/branches');
      setBranches(list);
      return list;
    } catch (e) {
      setError(e.message);
      return [];
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    reload();
  }, [reload]);

  // মনে রাখা branch আর তালিকায় না থাকলে প্রথমটা নিই
  useEffect(() => {
    if (branches.length === 0) return;
    if (!branches.some((b) => b.branchId === selectedId)) {
      setSelectedId(branches[0].branchId);
    }
  }, [branches, selectedId]);

  useEffect(() => {
    if (selectedId) localStorage.setItem(STORAGE_KEY, selectedId);
  }, [selectedId]);

  const value = useMemo(
    () => ({
      branches,
      loading,
      error,
      reload,
      selectedId,
      selected: branches.find((b) => b.branchId === selectedId) || null,
      select: setSelectedId,
    }),
    [branches, loading, error, reload, selectedId]
  );

  return <BranchContext.Provider value={value}>{children}</BranchContext.Provider>;
}
