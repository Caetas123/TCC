import unittest

from plan_workflow import plan_for


class WorkflowPlanTests(unittest.TestCase):
    def test_game_inputs(self):
        for path in ("Assets/Scenes/Arena.unity", "Packages/manifest.json", "ProjectSettings/ProjectVersion.txt"):
            with self.subTest(path=path):
                self.assertTrue(plan_for([path])["unity-required"])

    def test_validation_only(self):
        for paths in ([], ["README.md"], ["patch-notes/current.json"], ["scripts/publish-windows-game.ps1"],
                      [".github/workflows/game.yml"]):
            with self.subTest(paths=paths):
                self.assertFalse(plan_for(paths)["unity-required"])

    def test_documentation_combined_with_game_changes(self):
        self.assertTrue(plan_for(["README.md", "Assets/Scenes/Arena.unity"])["unity-required"])


if __name__ == "__main__":
    unittest.main()
