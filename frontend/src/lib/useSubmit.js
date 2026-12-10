import { useCallback, useRef, useState } from 'react';

// Double-click বা দ্রুত দুইবার চাপলে একটার বেশি submit যেন না হয়।
// state দিয়ে নয়, ref দিয়ে lock — কারণ state বদলাতে এক render দেরি হয়, তার মধ্যে দ্বিতীয় click ঢুকে যেতে পারে।
export function useSubmit(fn) {
  const locked = useRef(false);
  const latest = useRef(fn);
  latest.current = fn;
  const [submitting, setSubmitting] = useState(false);

  const run = useCallback(async (...args) => {
    // form-এর submit event হলে সবসময় আগে default আটকাই — lock থাকলেও।
    // নইলে দ্বিতীয় click-এ browser form-টাকে সাধারণভাবে submit করে পাতা reload করে ফেলে।
    const first = args[0];
    if (first && typeof first.preventDefault === 'function') first.preventDefault();

    if (locked.current) return undefined;
    locked.current = true;
    setSubmitting(true);
    try {
      return await latest.current(...args);
    } finally {
      locked.current = false;
      setSubmitting(false);
    }
  }, []);

  return [run, submitting];
}
