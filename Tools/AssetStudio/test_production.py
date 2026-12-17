"""Kısa dosya güvenliği testleri. Unity ve Blender açılmaz."""
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import production as prod


class ProductionTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        base = Path(temp.name)
        for target, name, path in [(prod, "ROOT", base / "jobs"), (prod.st, "REPO", base / "repo"),
                                   (prod.st, "WORK", base / "work")]:
            change = patch.object(target, name, path)
            change.start()
            self.addCleanup(change.stop)
        self.plan = base / "plan.json"
        self.row = dict(id="pilot", kind="animation", version=1, license="proje", licenseStatus="cleared",
                        source="move.json", references=["ref"], dependencies=["model"], technical=dict(loop=False, rootMotion=False, events=[]))
        prod.st.REPO.mkdir()
        for name in ("ref", "model"):
            (prod.st.REPO / name).write_bytes(b"x")
        prod.st.save_json(prod.st.REPO / "move.json", {"schema": "tb.move/1", "timing": {"fps": 60, "active": .14}})
        prod.st.save_json(self.plan, [self.row])
        self.folder = Path(prod.pack(self.plan, base)[0])

    def test_version_and_scope(self):
        with self.assertRaises(ValueError):
            prod.pack(self.plan, self.plan.parent)
        with self.assertRaises(ValueError):
            prod.asset_path("../bad", 1)
        with self.assertRaises(ValueError):
            prod.inside(prod.st.REPO, "../ref")
        self.assertEqual(prod.verify(self.folder)[1], "draft")

    def test_cleared_approval(self):
        prod.review(self.folder, "draft", "pending", "kontrol")
        prod.review(self.folder, "pending", "approved", "örnek")
        self.assertEqual(prod.verify(self.folder)[1], "approved")

    def test_review(self):
        with self.assertRaises(ValueError):
            prod.review(self.folder, "draft", "approved", "x")
        prod.review(self.folder, "draft", "pending", "x")
        with self.assertRaises(ValueError):
            prod.review(self.folder, "draft", "revision", "x")
        prod.review(self.folder, "pending", "revision", "x")
        with self.assertRaises(ValueError):
            prod.send(self.folder)
        self.assertEqual(prod.verify(self.folder)[1], "revision")

    def test_export_drift(self):
        (self.folder / "export/move.json").write_bytes(b"broken")
        with self.assertRaises(ValueError):
            prod.verify(self.folder)

    def test_dependency_drift(self):
        (prod.st.REPO / "model").write_bytes(b"edited")
        with self.assertRaises(ValueError):
            prod.verify(self.folder)

    def test_parry(self):
        self.row.update(kind="sfx", technical={"event": "PlayerParry"}, id="parry")
        ids = prod.st.REPO / "Assets/_Project/Scripts/Managers/AudioTypes.cs"
        ids.parent.mkdir(parents=True)
        ids.write_text("PlayerParry = 6,")
        prod.st.save_json(self.plan, [self.row])
        with self.assertRaisesRegex(ValueError, "korunan"):
            prod.pack(self.plan, self.plan.parent)


if __name__ == "__main__":
    unittest.main()
