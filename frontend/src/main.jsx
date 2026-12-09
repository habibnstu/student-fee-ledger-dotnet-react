import React from 'react';
import ReactDOM from 'react-dom/client';
import { BrowserRouter } from 'react-router-dom';
import App from './App.jsx';
import { BranchProvider } from './components/BranchContext.jsx';
import ErrorBoundary from './components/ErrorBoundary.jsx';
import { ToastProvider } from './components/Toast.jsx';
import './styles.css';

ReactDOM.createRoot(document.getElementById('root')).render(
  <React.StrictMode>
    <ErrorBoundary>
      <ToastProvider>
        <BranchProvider>
          <BrowserRouter>
            <App />
          </BrowserRouter>
        </BranchProvider>
      </ToastProvider>
    </ErrorBoundary>
  </React.StrictMode>
);
