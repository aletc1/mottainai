import { execFileSync } from 'node:child_process';
import { readFileSync, rmSync } from 'node:fs';

/** Removes the throwaway database, the mock provider and the fake Enable Banking. */
export default function globalTeardown() {
  // E2E_KEEP=1 leaves the stack up, to look at it in a browser by hand; remove it afterwards with `docker compose -f compose.yaml down --volumes`.
  if (process.env.E2E_KEEP) return;
  try {
    process.kill(Number(readFileSync('.fake-enable-banking.pid', 'utf8')));
    rmSync('.fake-enable-banking.pid');
  } catch {
    // already gone
  }
  execFileSync('docker', ['compose', '-f', 'compose.yaml', 'down', '--volumes', '--remove-orphans'], {
    stdio: 'inherit'
  });
}
