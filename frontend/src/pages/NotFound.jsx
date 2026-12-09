import { Link } from 'react-router-dom';

export default function NotFound() {
  return (
    <section>
      <h1>পাতাটি পাওয়া যায়নি</h1>
      <p>আপনি যে ঠিকানায় গিয়েছেন সেখানে কিছু নেই।</p>
      <Link to="/">হোম পাতায় ফিরুন</Link>
    </section>
  );
}
