import React, { Component } from 'react';
import type { ErrorInfo } from 'react';

import type { AppErrorBoundaryProps, AppErrorBoundaryState } from '../../../types/common.types';
import { CrashFallback } from './CrashFallback';

// React only supports error boundaries as class components (no hook equivalent).
// Kept as a thin shell; the UI lives in CrashFallback. Restarting remounts the children,
// so the navigator comes back at its initial (home) route.
export class AppErrorBoundary extends Component<AppErrorBoundaryProps, AppErrorBoundaryState> {
  state: AppErrorBoundaryState = { hasError: false };

  static getDerivedStateFromError = (): AppErrorBoundaryState => ({ hasError: true });

  componentDidCatch = (error: Error, info: ErrorInfo) => {
    console.error('[AppErrorBoundary]', error, info.componentStack);
  };

  handleRestart = () => this.setState({ hasError: false });

  render() {
    return this.state.hasError ? <CrashFallback onRestart={this.handleRestart} /> : this.props.children;
  }
}
