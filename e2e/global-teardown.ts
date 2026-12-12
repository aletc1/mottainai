import { execFileSync } from 'node:child_process';

/** Removes the throwaway database and the mock provider. */
export default function globalTeardown() {
  execFileSync('docker', ['compose', '-f', 'compose.yaml', 'down', '--volumes', '--remove-orphans'], {
    stdio: 'inherit'
  });
}
