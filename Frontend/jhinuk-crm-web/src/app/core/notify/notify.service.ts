import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ProblemDetails } from '../models/common.models';

export function problemOf(err: unknown): ProblemDetails | null {
  if (err instanceof HttpErrorResponse && err.error && typeof err.error === 'object') return err.error as ProblemDetails;
  return null;
}

/** Human-readable message for any API error. */
export function errorMessage(err: unknown): string {
  if (err instanceof HttpErrorResponse) {
    if (err.status === 0) return 'Cannot reach the server. Check your internet connection.';
    if (err.status === 429) return 'Too many attempts. Please wait a moment and try again.';
    const p = problemOf(err);
    if (p?.errors) {
      const first = Object.values(p.errors)[0];
      if (first?.length) return first[0];
    }
    if (p?.detail) return p.detail;
  }
  return 'Something went wrong. Please try again.';
}

/** Field → first error message, for showing under form inputs. */
export function fieldErrors(err: unknown): Record<string, string> {
  const errors = problemOf(err)?.errors ?? {};
  return Object.fromEntries(Object.entries(errors).map(([k, v]) => [k.split('.').pop()!, v[0]]));
}

@Injectable({ providedIn: 'root' })
export class NotifyService {
  private readonly messages = inject(MessageService);
  private readonly confirmation = inject(ConfirmationService);

  success(detail: string, summary = 'Done'): void {
    this.messages.add({ severity: 'success', summary, detail, life: 3000 });
  }

  info(detail: string, summary = 'Info'): void {
    this.messages.add({ severity: 'info', summary, detail, life: 4000 });
  }

  error(err: unknown, summary = 'Error'): void {
    this.messages.add({ severity: 'error', summary, detail: typeof err === 'string' ? err : errorMessage(err), life: 6000 });
  }

  confirm(message: string, accept: () => void, opts: { header?: string; danger?: boolean; acceptLabel?: string } = {}): void {
    this.confirmation.confirm({
      message,
      header: opts.header ?? 'Please confirm',
      icon: opts.danger ? 'pi pi-exclamation-triangle' : 'pi pi-question-circle',
      acceptLabel: opts.acceptLabel ?? 'Yes',
      rejectLabel: 'Cancel',
      acceptButtonProps: { severity: opts.danger ? 'danger' : 'primary' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept,
    });
  }
}
