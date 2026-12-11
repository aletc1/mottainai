import { useGet } from '@/hooks/core';

export type HealthState = 'Healthy' | 'Degraded' | 'Unhealthy';

export interface HealthCheck {
  name: string;
  status: HealthState;
}

export interface HealthStatus {
  status: HealthState;
  totalDurationMs: number;
  checks: HealthCheck[];
}

/** GET /api/health. A 503 still carries the per-check statuses, so it is treated as data rather than as an error. */
export function useHealth() {
  return useGet<HealthStatus>(['health'], '/api/health', { acceptStatuses: [503] });
}
