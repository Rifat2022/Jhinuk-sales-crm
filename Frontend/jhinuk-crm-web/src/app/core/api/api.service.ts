import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type QueryValue = string | number | boolean | null | undefined | readonly (string | number)[];
export type QueryParams = Record<string, QueryValue>;

/**
 * Thin typed wrapper around HttpClient. Paths are relative to /api/v1; the auth interceptor turns them into absolute
 * URLs inside the native app (see ApiBase).
 */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  readonly base = '/api/v1';

  get<T>(path: string, query?: QueryParams): Observable<T> {
    return this.http.get<T>(this.url(path), { params: toParams(query) });
  }

  post<T>(path: string, body: unknown = {}, query?: QueryParams): Observable<T> {
    return this.http.post<T>(this.url(path), body, { params: toParams(query) });
  }

  put<T>(path: string, body: unknown = {}): Observable<T> {
    return this.http.put<T>(this.url(path), body);
  }

  delete<T = void>(path: string): Observable<T> {
    return this.http.delete<T>(this.url(path));
  }

  upload<T>(path: string, file: File, extra?: Record<string, string | null | undefined>): Observable<T> {
    const form = new FormData();
    form.append('file', file, file.name);
    Object.entries(extra ?? {}).forEach(([k, v]) => v != null && v !== '' && form.append(k, v));
    return this.http.post<T>(this.url(path), form);
  }

  download(path: string, query?: QueryParams): Observable<Blob> {
    return this.http.get(this.url(path), { params: toParams(query), responseType: 'blob' });
  }

  private url(path: string): string {
    return `${this.base}/${path.replace(/^\//, '')}`;
  }
}

export function toParams(query?: QueryParams): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries(query ?? {})) {
    if (value === null || value === undefined || value === '') continue;
    if (Array.isArray(value)) value.forEach((v) => (params = params.append(key, String(v))));
    else params = params.set(key, String(value));
  }
  return params;
}

export function saveBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
