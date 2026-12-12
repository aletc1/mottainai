import { execFileSync } from 'node:child_process';
import { readFileSync, rmSync } from 'node:fs';

/** Removes the throwaway database, the mock provider and the fake Enable Banking. */
export default function globalTeardown() {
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
