export { cn } from 'cn';

const guid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** A route parameter goes into an API path, so only a real id may: `..%2F` in an address would otherwise reach another endpoint. */
export function isGuid(value: string | undefined): value is string {
  return value !== undefined && guid.test(value);
}
