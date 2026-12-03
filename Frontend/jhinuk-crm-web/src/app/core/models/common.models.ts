export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasNext: boolean;
}

/** RFC 7807 problem details returned by the API (`code` and `errors` are added by GlobalExceptionHandler). */
export interface ProblemDetails {
  status: number;
  title: string;
  detail?: string;
  code?: string;
  correlationId?: string;
  errors?: Record<string, string[]>;
}

export interface UserRef {
  id: string;
  fullName: string;
  avatarUrl: string | null;
}
