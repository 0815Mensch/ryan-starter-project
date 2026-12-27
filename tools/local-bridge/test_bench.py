import os
import pathlib
import subprocess
import sys
import unittest

BRIDGE = pathlib.Path(__file__).resolve().parent


class BenchTests(unittest.TestCase):
    def test_bench_stops_without_a_model(self):
        env = {k: v for k, v in os.environ.items() if k != "LOCAL_CODER_MODEL"}
        run = subprocess.run([sys.executable, "bench.py"], cwd=BRIDGE, env=env,
                             capture_output=True, text=True, timeout=120)
        self.assertNotEqual(run.returncode, 0)
        self.assertIn("model argument", run.stderr)


if __name__ == "__main__":
    unittest.main()
