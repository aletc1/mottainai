import { execFileSync } from 'node:child_process';
import { readFileSync, rmSync } from 'node:fs';

/** Removes the throwaway database, the mock provider the fake Enable Banking and the fake market data. */
export default function globalTeardown() {
  // E2E_KEEP=1 leaves the stack up, to look at it in a browser by hand; remove it afterwards with `docker compose -f compose.yaml down --volumes`.
  if (process.env.E2E_KEEP) return;
  for (const pidFile of ['.fake-enable-banking.pid', '.fake-market.pid']) {
    try {
      process.kill(Number(readFileSync(pidFile, 'utf8')));
      rmSync(pidFile);
    } catch {
      // already gone
    }
  }
  execFileSync('docker', ['compose', '-f', 'compose.yaml', 'down', '--volumes', '--remove-orphans'], {
    stdio: 'inherit'
  });
}
