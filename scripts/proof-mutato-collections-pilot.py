"""Fixed collections Mutato entrypoint; invoked only by its trusted manual workflow."""
import importlib.machinery
import importlib.util
import os
from pathlib import Path
import sys

# Resolve the shared implementation only from the checked-out repository's scripts
# directory; neither command arguments nor PYTHONPATH may select an alternate module.
root = Path(os.environ["GITHUB_WORKSPACE"]).resolve(strict=True)
scripts = root / "scripts"
own = scripts / "proof-mutato-collections-pilot.py"
expected = scripts / "mutato_pilot_common.py"
if Path(__file__).resolve(strict=True) != own or not expected.is_file() or expected.is_symlink() or (scripts / "__pycache__").exists():
    raise SystemExit("Untrusted Mutato helper location")
spec = importlib.util.find_spec("mutato_pilot_common")
if spec is None or spec.origin != str(expected) or not isinstance(spec.loader, importlib.machinery.SourceFileLoader):
    raise SystemExit("Shared Mutato implementation not from trusted checkout")

sys.dont_write_bytecode = True
from mutato_pilot_common import run_collections

if __name__ == "__main__":
    run_collections()
