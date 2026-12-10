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
        <h1>Something went wrong</h1>
        <p>An unexpected problem occurred while showing this page. The information you entered has not been lost on the server.</p>
        <button type="button" onClick={() => window.location.reload()}>
          Reload page
        </button>
      </div>
    );
  }
}
