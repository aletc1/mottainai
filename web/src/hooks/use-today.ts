import { useSession } from '@/hooks/data/session';
import { todayIn } from '@/lib/period';

/** Today's date (YYYY-MM-DD) in the family's time zone, which the session carries. Madrid until the session is known. */
export function useToday(): string {
  const { data } = useSession();
  return todayIn(data?.tenant?.timeZone);
}
