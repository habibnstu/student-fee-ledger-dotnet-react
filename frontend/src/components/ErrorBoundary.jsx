import { Component } from 'react';

// render-এর সময় কোনো component ভাঙলে blank page-এর বদলে বাংলা বার্তা দেখায়
export default class ErrorBoundary extends Component {
  constructor(props) {
    super(props);
    this.state = { hasError: false };
  }

  static getDerivedStateFromError() {
    return { hasError: true };
  }

  componentDidCatch(error, info) {
    console.error(error, info);
  }

  render() {
    if (!this.state.hasError) return this.props.children;
    return (
      <div className="boundary">
        <h1>কিছু একটা সমস্যা হয়েছে</h1>
        <p>পাতাটি দেখাতে গিয়ে অপ্রত্যাশিত সমস্যা হয়েছে। আপনার দেওয়া তথ্য সার্ভারে হারায়নি।</p>
        <button type="button" onClick={() => window.location.reload()}>
          পাতাটি আবার লোড করুন
        </button>
      </div>
    );
  }
}
