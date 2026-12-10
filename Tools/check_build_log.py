#!/usr/bin/env python3
"""Reject Unity's success exit when a required Vision shader failed to compile."""
from pathlib import Path
import re
import sys

def shader_errors(text):
    return re.findall(r"^Shader error in ['\"](?:Vision|VoidEternity)/[^'\"]+['\"]:.*$",text,re.MULTILINE)

if __name__=='__main__':
    path=Path(sys.argv[1]);errors=shader_errors(path.read_text(errors='replace'))
    if errors:
        print('Build rejected: required shader compilation failed.\n'+'\n'.join(errors[:12]),file=sys.stderr)
        raise SystemExit(1)
