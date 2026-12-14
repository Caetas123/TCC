import os
import subprocess
from pathlib import Path


def changed_paths(base):
    commit = f"{base}^{{commit}}"
    valid_base = base and subprocess.run(
        ["git", "cat-file", "-e", commit], capture_output=True, check=False
    ).returncode == 0
    if valid_base:
        command = ["git", "diff", "--name-only", "--no-renames", "-z", base, "HEAD", "--"]
    else:
        print("The base commit is unavailable. Planning against all tracked files.")
        command = ["git", "ls-files", "-z"]
    return [os.fsdecode(path) for path in subprocess.check_output(command).split(b"\0") if path]


def write_plan(plan):
    lines = [f"{key}={str(value).lower()}" for key, value in plan.items()]
    with Path(os.environ["GITHUB_OUTPUT"]).open("a", encoding="utf-8") as output:
        output.write("\n".join(lines) + "\n")
    with Path(os.environ["GITHUB_STEP_SUMMARY"]).open("a", encoding="utf-8") as summary:
        summary.write("### Workflow plan\n\n")
        for key, enabled in plan.items():
            summary.write(f"- {key}: {'run' if enabled else 'skip'}\n")


def plan_for(paths):
    return {"unity-required": any(path.startswith(("Assets/", "Packages/", "ProjectSettings/")) for path in paths)}


if __name__ == "__main__":
    write_plan(plan_for(changed_paths(os.environ.get("CHANGE_BASE", ""))))
