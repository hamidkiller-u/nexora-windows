import contextlib,importlib.util,io,json,sys,tempfile,unittest
from pathlib import Path
from unittest.mock import patch

class PublicationPolicyChecks(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.addCleanup(self.temp.cleanup)
        self.root=Path(self.temp.name)
        for arch in ['x64','x86']:(self.root/f'Nexora-Setup-0.9.7-{arch}.exe').write_bytes(b'MZ'+b'\0'*1_000_000)
        for name in ['windows-update.json','SHA256SUMS.txt','source.zip','Nexora-Windows-Update-old.zip','unrelated.exe']:(self.root/name).write_text('must not be published')
        spec=importlib.util.spec_from_file_location('publication',Path(__file__).resolve().parents[1]/'eng/publish-installers.py')
        self.module=importlib.util.module_from_spec(spec);spec.loader.exec_module(self.module)
    def execute(self,version='0.9.7'):
        output=io.StringIO()
        with patch.object(sys,'argv',['publish-installers.py','--version',version,'--directory',str(self.root),'--commit','a'*40]),patch('urllib.request.urlopen',side_effect=AssertionError('Validation must be offline')),contextlib.redirect_stdout(output):self.module.main()
        return json.loads(output.getvalue())
    def test_allowlist_excludes_every_technical_file(self):
        result=self.execute()
        self.assertEqual(result['assets'],['Nexora-Setup-0.9.7-x64.exe','Nexora-Setup-0.9.7-x86.exe'])
        self.assertFalse(result['publish'])
    def test_missing_architecture_fails_closed(self):
        (self.root/'Nexora-Setup-0.9.7-x86.exe').rename(self.root/'missing.exe')
        with self.assertRaises(FileNotFoundError):self.execute()
    def test_invalid_version_is_rejected(self):
        with self.assertRaises(ValueError):self.execute('../0.9.7')

if __name__=='__main__':unittest.main()
