from pathlib import Path
import contextlib
import hashlib
import importlib.util
import io
import json
import sys
import tempfile
import unittest
from unittest.mock import call, patch


MODULE_PATH = Path(__file__).resolve().parents[1] / 'validate-docs.py'
DEFINITION = importlib.util.spec_from_file_location('documentation_validation', MODULE_PATH)
validator = importlib.util.module_from_spec(DEFINITION)
sys.modules[DEFINITION.name] = validator
DEFINITION.loader.exec_module(validator)


class DocumentationValidationTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(prefix='documentation-validation-')
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.files = []
        self.write('README.md', '# Entrada\n')

    def write(self, name, content, tracked=True):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        if isinstance(content, bytes):
            path.write_bytes(content)
        else:
            path.write_text(content, encoding='utf-8')
        if tracked and name not in self.files:
            self.files.append(name)
        return path

    def validate(self, contract_path=None, files=None):
        return validator.validate(
            self.root,
            contract_path=contract_path,
            links_only=contract_path is None,
            files=list(self.files) if files is None else files,
        )

    def contract(self, **overrides):
        data = {
            'version': 1,
            'documents': [
                {'path': name, 'role': 'reference', 'domain': 'documentation', 'status': 'current'}
                for name in sorted(self.files) if name.lower().endswith('.md')
            ],
            'entrypoints': {'README.md': {'max_lines': 1000, 'max_bytes': 100000}},
            'required': ['README.md'],
            'required_links': [],
            'moves': [],
        }
        data.update(overrides)
        return self.write('docs/documentation-contract.json', json.dumps(data, ensure_ascii=False))

    def assert_valid(self, report):
        self.assertEqual([], report['errors'])
        self.assertGreater(report['totals']['documents'], 0)

    def assert_finding(self, report, needle):
        self.assertTrue(report['errors'], report)
        self.assertTrue(
            any(needle in ' '.join(str(error.get(key, '')) for key in ('path', 'target', 'message'))
                for error in report['errors']),
            report['errors'],
        )
        for error in report['errors']:
            self.assertIsInstance(error['code'], str)
            self.assertTrue(error['code'])
            self.assertIsInstance(error['message'], str)
            self.assertTrue(error['message'])

    def cli(self, *arguments, expect_discovery=True):
        output = io.StringIO()
        errors = io.StringIO()
        failure = None if expect_discovery else AssertionError('Discovery must not be called')
        with patch.object(validator, 'list_files', return_value=list(self.files), side_effect=failure) as discovery:
            with contextlib.redirect_stdout(output), contextlib.redirect_stderr(errors):
                code = validator.main(['--root', str(self.root), *arguments])
        self.assertEqual(expect_discovery, discovery.called)
        return code, output.getvalue(), errors.getvalue()

    def test_local_link_and_external_url_are_counted_without_network(self):
        self.write('docs/guide.md', '# Guia\n')
        self.write('README.md', '# Entrada\n[Guia](docs/guide.md)\n[Externo](https://example.invalid/absent)\n')
        report = self.validate()
        self.assert_valid(report)
        self.assertEqual(2, report['totals']['documents'])
        self.assertEqual(1, report['totals']['external_links'])
        self.assertGreaterEqual(report['totals']['markdown_links'], 1)

    def test_discovery_preserves_unicode_spaces_and_uses_nul_delimiters(self):
        names = ['README.md', 'docs/Título com espaços.md', 'vault-app-agendamentos/Nota ç.MD']
        encoded = ('\0'.join(names) + '\0').encode('utf-8')
        with patch.object(validator, 'git', side_effect=[encoded, b'']) as discovery:
            self.assertEqual(sorted(names), validator.list_files(self.root))
        discovery.assert_has_calls([
            call(self.root, 'ls-files', '--cached', '--others', '--exclude-standard', '-z'),
            call(self.root, 'ls-files', '--deleted', '-z'),
        ])
        self.assertEqual(2, discovery.call_count)

    def test_unstaged_deletion_breaks_old_links_and_preserves_new_nonignored_paths(self):
        removed = self.write('docs/old.md', '# Caminho antigo\n')
        removed.unlink()
        self.write('docs/new.md', '# Caminho novo\n')
        self.write('README.md', '# Entrada\n[Antigo](docs/old.md)\n[Novo](docs/new.md)\n')
        encoded = ('\0'.join(self.files) + '\0').encode('utf-8')
        with patch.object(validator, 'git', side_effect=[encoded, b'docs/old.md\0']):
            discovered = validator.list_files(self.root)
        self.assertNotIn('docs/old.md', discovered)
        self.assertIn('docs/new.md', discovered)
        report = self.validate(files=discovered)
        self.assert_finding(report, 'docs/old.md')
        self.assertEqual({'docs/old.md'}, {item['target'] for item in report['errors']})
        self.write('README.md', '# Entrada\n[Novo](docs/new.md)\n')
        self.assert_valid(self.validate(files=discovered))

    def test_uppercase_markdown_extension_is_not_dropped_from_inventory(self):
        self.write('docs/GUIA.MD', '# Guia\n')
        self.write('README.md', '# Entrada\n[Guia](docs/GUIA.MD#guia)\n')
        report = self.validate(self.contract())
        self.assert_valid(report)
        self.assertEqual(2, report['totals']['documents'])

    def test_missing_local_target_has_a_source_diagnostic(self):
        self.write('README.md', '# Entrada\n[Guia](docs/missing.md)\n')
        self.assert_finding(self.validate(), 'docs/missing.md')

    def test_existing_ignored_target_does_not_validate_a_portable_link(self):
        self.write('work/private-guide.md', '# Somente local\n', tracked=False)
        self.write('README.md', '# Entrada\n[Guia](work/private-guide.md)\n')
        self.assert_finding(self.validate(), 'work/private-guide.md')

    def test_repository_escape_and_machine_local_destinations_are_rejected(self):
        for destination in [
            '../outside.md',
            '%2e%2e/outside.md',
            'file:/tmp/outside.md',
            'file:///tmp/outside.md',
            'C:/outside.md',
            r'C:\outside.md',
        ]:
            with self.subTest(destination=destination):
                self.write('README.md', '# Entrada\n[Fora](' + destination + ')\n')
                self.assert_finding(self.validate(), 'outside.md')

    def test_repository_and_parent_directory_links_resolve_inside_inventory(self):
        self.write('README.md', '# Entrada\n[Repo](.)\n[Docs](docs/)\n')
        self.write('docs/guide.md', '# Guia\n[Parent](../)\n')
        report = self.validate()
        self.assert_valid(report)
        self.assertEqual(2, report['totals']['documents'])
        self.assertEqual(3, report['totals']['markdown_links'])

    def test_invalid_utf8_document_is_reported_as_a_document_failure(self):
        self.write('docs/broken.md', b'# Documento\n\xff\n')
        report = self.validate()
        self.assert_finding(report, 'docs/broken.md')
        self.assertEqual(2, report['totals']['documents'])
        code, output, errors = self.cli('--links-only', '--format', 'json')
        self.assertEqual(1, code)
        self.assertEqual('', errors)
        self.assert_finding(json.loads(output), 'docs/broken.md')

    def test_unicode_spaces_titles_percent_encoding_and_parentheses(self):
        self.write('docs/Guia (versão 2).md', '# Guia\n')
        self.write('docs/Parenteses(internos).md', '# Parênteses\n')
        self.write('README.md', '\n'.join([
            '# Entrada',
            '[Codificado](docs/Guia%20%28vers%C3%A3o%202%29.md "Título com espaços")',
            "[Literal](<docs/Guia (versão 2).md> 'Outro título')",
            r'[Escapado](docs/Parenteses\(internos\).md)',
            '[Balanceado](docs/Parenteses(internos).md)',
            '',
        ]))
        report = self.validate()
        self.assert_valid(report)
        self.assertEqual(3, report['totals']['documents'])
        self.assertGreaterEqual(report['totals']['markdown_links'], 4)

    def test_images_reference_definitions_and_wiki_aliases(self):
        self.write('assets/figura (1).svg', '<svg></svg>\n')
        self.write('docs/guide.md', '# Guia\n')
        self.write('vault-app-agendamentos/Nota única.md', '# Nota única\n')
        self.write('vault-app-agendamentos/Entrada.md', '[[Nota única|Nome apresentado]]\n')
        self.write('README.md', '\n'.join([
            '# Entrada',
            '![Figura](<assets/figura (1).svg> "Imagem")',
            '[Guia][ GUIA ]',
            '[guia]: docs/guide.md "Título"',
            '',
        ]))
        report = self.validate()
        self.assert_valid(report)
        self.assertEqual(1, report['totals']['wikilinks'])
        self.assertGreaterEqual(report['totals']['markdown_links'], 2)

    def test_missing_reference_definition_is_not_silently_skipped(self):
        self.write('README.md', '# Entrada\n[Guia][referencia-ausente]\n')
        self.assert_finding(self.validate(), 'referencia-ausente')

    def test_image_nested_in_a_link_is_checked_before_its_parent_link_passes(self):
        self.write('README.md', '# Entrada\n[![Figura](assets/missing.png)](README.md)\n')
        self.assert_finding(self.validate(), 'assets/missing.png')
        self.write('assets/missing.png', b'\x89PNG\r\n')
        report = self.validate()
        self.assert_valid(report)
        self.assertGreaterEqual(report['totals']['markdown_links'], 2)

    def test_wiki_alias_does_not_hide_a_missing_note(self):
        self.write('vault-app-agendamentos/Entrada.md', '[[Nota ausente|Rótulo existente]]\n')
        self.assert_finding(self.validate(), 'Nota ausente')

    def test_ambiguous_wiki_basename_is_rejected(self):
        self.write('vault-app-agendamentos/a/Nota.md', '# Nota A\n')
        self.write('vault-app-agendamentos/b/Nota.md', '# Nota B\n')
        self.write('vault-app-agendamentos/Entrada.md', '[[Nota|Rótulo]]\n')
        self.assert_finding(self.validate(), 'Nota')

    def test_heading_rename_breaks_an_existing_fragment(self):
        self.write('docs/guide.md', '# Guia\n\n## Recebimento manual\n')
        self.write('README.md', '# Entrada\n[Guia](docs/guide.md#recebimento-manual)\n')
        self.assert_valid(self.validate())
        self.write('docs/guide.md', '# Guia\n\n## Confirmação manual\n')
        self.assert_finding(self.validate(), 'recebimento-manual')

    def test_duplicate_heading_suffixes_match_the_existing_occurrences(self):
        self.write('docs/guide.md', '# Guia\n\n## Recebimento\n\n## Recebimento\n')
        self.write('README.md', '# Entrada\n[Segundo](docs/guide.md#recebimento-1)\n')
        report = self.validate()
        self.assert_valid(report)
        self.assertEqual(1, report['totals']['fragments'])
        self.write('README.md', '# Entrada\n[Terceiro](docs/guide.md#recebimento-2)\n')
        self.assert_finding(self.validate(), 'recebimento-2')

    def test_heading_entities_are_decoded_before_fragment_generation(self):
        self.write('docs/guide.md', '# A &amp; B\n')
        self.write('README.md', '# Entrada\n[Seção](docs/guide.md#a--b)\n')
        self.assert_valid(self.validate())
        self.write('README.md', '# Entrada\n[Seção](docs/guide.md#a-amp-b)\n')
        self.assert_finding(self.validate(), 'a-amp-b')

    def test_frontmatter_comments_and_both_code_fences_do_not_create_links(self):
        self.write('docs/guide.md', '# Guia\n')
        self.write('README.md', '\n'.join([
            '---',
            'description: "[Exemplo](missing-frontmatter.md)"',
            '---',
            '# Entrada',
            '<!-- [Exemplo](missing-comment.md) -->',
            '```markdown',
            '[Exemplo](missing-backticks.md)',
            '```',
            '~~~markdown',
            '[Exemplo](missing-tildes.md)',
            '~~~',
            '[Guia](docs/guide.md)',
            '',
        ]))
        report = self.validate()
        self.assert_valid(report)
        self.assertEqual(1, report['totals']['markdown_links'])

    def test_inline_code_and_escaped_link_openers_do_not_create_links(self):
        self.write('docs/guide.md', '# Guia\n')
        self.write('README.md', '\n'.join([
            '# Entrada',
            '`[Exemplo](missing-code.md)`',
            r'\[Exemplo](missing-escaped.md)',
            '[Guia](docs/guide.md)',
            '',
        ]))
        report = self.validate()
        self.assert_valid(report)
        self.assertEqual(1, report['totals']['markdown_links'])

    def test_required_document_must_exist_in_the_discovered_inventory(self):
        contract = self.contract(required=['docs/required.md'])
        self.assert_finding(self.validate(contract), 'docs/required.md')

    def test_contract_cannot_omit_a_discovered_document_or_invent_a_missing_one(self):
        self.write('docs/guide.md', '# Guia\n')
        for missing, phantom in [(True, False), (False, True)]:
            with self.subTest(missing=missing, phantom=phantom):
                contract = self.contract()
                data = json.loads(contract.read_text(encoding='utf-8'))
                if missing:
                    data['documents'] = [item for item in data['documents'] if item['path'] != 'docs/guide.md']
                if phantom:
                    data['documents'].append({'path': 'docs/phantom.md', 'role': 'reference', 'domain': 'documentation', 'status': 'current'})
                contract.write_text(json.dumps(data), encoding='utf-8')
                self.assert_finding(self.validate(contract), 'docs/guide.md' if missing else 'docs/phantom.md')

    def test_required_link_is_checked_and_repaired_without_changing_inventory(self):
        self.write('docs/guide.md', '# Guia\n')
        contract = self.contract(required_links=[{'source': 'README.md', 'target': 'docs/guide.md'}])
        self.assert_finding(self.validate(contract), 'docs/guide.md')
        self.write('README.md', '# Entrada\n[Guia](docs/guide.md)\n')
        self.assert_valid(self.validate(contract))

    def test_document_status_must_be_listed_when_the_contract_declares_statuses(self):
        contract = self.contract(statuses=['vigente'])
        self.assert_finding(self.validate(contract), 'current')
        contract = self.contract(statuses=['vigente', 'current'])
        self.assert_valid(self.validate(contract))

    def test_invalid_status_list_is_a_configuration_error(self):
        for statuses in [[], 'current', ['current', 'current'], ['']]:
            with self.subTest(statuses=statuses):
                contract = self.contract(statuses=statuses)
                with self.assertRaises(validator.ConfigurationError):
                    self.validate(contract)

    def test_canonical_cycles_are_rejected(self):
        self.write('docs/a.md', '# A\n[B](b.md)\n')
        self.write('docs/b.md', '# B\n[A](a.md)\n')
        contract = self.contract()
        data = json.loads(contract.read_text(encoding='utf-8'))
        for document in data['documents']:
            if document['path'] == 'docs/a.md':
                document['canonical'] = 'docs/b.md'
            elif document['path'] == 'docs/b.md':
                document['canonical'] = 'docs/a.md'
        contract.write_text(json.dumps(data), encoding='utf-8')
        self.assert_finding(self.validate(contract), 'docs/a.md')

    def test_compatibility_move_requires_a_stub_link_to_the_destination(self):
        self.write('docs/old.md', '# Caminho conservado\n')
        self.write('docs/new.md', '# Destino\n')
        contract = self.contract(moves=[{'source': 'docs/old.md', 'target': 'docs/new.md', 'compatibility': True}])
        self.assert_finding(self.validate(contract), 'docs/old.md')
        self.write('docs/old.md', '# Caminho conservado\n[Destino](new.md)\n')
        self.assert_valid(self.validate(contract))

    def test_move_without_compatibility_accepts_only_the_new_path(self):
        self.write('docs/new.md', '# Destino\n')
        contract = self.contract(moves=[{'source': 'docs/old.md', 'target': 'docs/new.md', 'compatibility': False}])
        self.assert_valid(self.validate(contract))
        self.write('docs/old.md', '# Caminho antigo ainda presente\n')
        data = json.loads(contract.read_text(encoding='utf-8'))
        data['documents'].append({'path': 'docs/old.md', 'role': 'reference', 'domain': 'documentation', 'status': 'current'})
        contract.write_text(json.dumps(data), encoding='utf-8')
        self.assert_finding(self.validate(contract), 'docs/old.md')

    def test_entrypoint_limits_use_lines_and_utf8_bytes(self):
        content = '# Entrada\n\náááá\n'
        self.write('README.md', content)
        for limits in [
            {'max_lines': 2, 'max_bytes': 1000},
            {'max_lines': 100, 'max_bytes': len(content.encode('utf-8')) - 1},
        ]:
            with self.subTest(limits=limits):
                contract = self.contract(entrypoints={'README.md': limits})
                self.assert_finding(self.validate(contract), 'README.md')

    def snapshot_contract(self, content, declared_hash=None):
        self.write('docs/archive.md', content)
        contract = self.contract()
        data = json.loads(contract.read_text(encoding='utf-8'))
        for document in data['documents']:
            if document['path'] == 'docs/archive.md':
                document['snapshot'] = {
                    'source_path': 'docs/source-before-rename.md',
                    'source_sha': 'a' * 40,
                    'sha256': declared_hash or hashlib.sha256(content).hexdigest(),
                }
        contract.write_text(json.dumps(data), encoding='utf-8')
        return contract

    def git_snapshot(self, content, returncode=0):
        def git(root, *arguments):
            self.assertEqual(self.root, root)
            if returncode:
                raise validator.ConfigurationError('source unavailable')
            if arguments == ('show', 'a' * 40 + ':docs/source-before-rename.md'):
                return content
            self.assertEqual(('ls-tree', '-rz', '--name-only', 'a' * 40), arguments)
            return b'docs/source-before-rename.md\0'
        return patch.object(validator, 'git', side_effect=git)

    def test_snapshot_requires_matching_declared_git_and_current_bytes(self):
        content = b'# Registro congelado\n\nTexto original.\n'
        contract = self.snapshot_contract(content)
        with self.git_snapshot(content) as proof:
            report = self.validate(contract)
        self.assert_valid(report)
        self.assertTrue(proof.called)
        self.assertEqual(1, report['totals']['frozen_documents'])
        self.assertEqual(1, len(report['frozen']))

    def test_snapshot_hash_mismatches_are_detected_independently(self):
        original = b'# Registro congelado\n\nTexto original.\n'
        changed = b'# Registro congelado\n\nTexto alterado.\n'
        for current, source, declared in [
            (changed, original, hashlib.sha256(original).hexdigest()),
            (original, changed, hashlib.sha256(original).hexdigest()),
            (original, original, '0' * 64),
        ]:
            with self.subTest(current=current, source=source, declared=declared):
                contract = self.snapshot_contract(current, declared)
                with self.git_snapshot(source):
                    self.assert_finding(self.validate(contract), 'docs/archive.md')

    def test_missing_git_snapshot_proof_is_not_a_verified_frozen_document(self):
        content = b'# Registro congelado\n'
        contract = self.snapshot_contract(content)
        with self.git_snapshot(b'', returncode=128):
            report = self.validate(contract)
        self.assert_finding(report, 'docs/archive.md')
        self.assertEqual(0, report['totals']['frozen_documents'])
        self.assertEqual([], report['frozen'])

    def test_proven_frozen_links_are_reported_separately_from_current_errors(self):
        content = b'# Registro congelado\n\n[Historico](removed.md)\n'
        contract = self.snapshot_contract(content)
        with self.git_snapshot(content):
            report = self.validate(contract)
        self.assert_valid(report)
        self.assertEqual(1, report['totals']['frozen_documents'])
        self.assertEqual(1, len(report['frozen']))
        self.assertTrue(report['frozen'][0]['legacy_errors'])
        self.assertEqual(0, report['totals']['markdown_links'])

    def test_freezing_every_document_cannot_approve_an_empty_current_inventory(self):
        content = b'# Entrada congelada\n'
        self.write('README.md', content)
        contract = self.contract(documents=[{
            'path': 'README.md',
            'role': 'reference',
            'domain': 'documentation',
            'status': 'current',
            'snapshot': {
                'source_path': 'docs/source-before-rename.md',
                'source_sha': 'a' * 40,
                'sha256': hashlib.sha256(content).hexdigest(),
            },
        }])
        with self.git_snapshot(content):
            report = self.validate(contract)
        self.assertIn('active-inventory-empty', {item['code'] for item in report['errors']})

    def test_zero_markdown_documents_is_a_configuration_error(self):
        with self.assertRaises(validator.ConfigurationError):
            self.validate(files=[])

    def test_empty_document_contract_is_a_configuration_error(self):
        contract = self.contract(documents=[])
        with self.assertRaises(validator.ConfigurationError):
            self.validate(contract)

    def test_required_paths_and_entrypoint_budgets_cannot_be_empty(self):
        for overrides in [{'required': []}, {'entrypoints': {}}]:
            with self.subTest(overrides=overrides):
                contract = self.contract(**overrides)
                with self.assertRaises(validator.ConfigurationError):
                    self.validate(contract)

    def test_invalid_contract_json_is_a_configuration_error(self):
        contract = self.write('docs/documentation-contract.json', '{')
        with self.assertRaises(validator.ConfigurationError):
            self.validate(contract)

    def test_cli_success_reports_nonzero_document_count(self):
        code, output, errors = self.cli('--links-only', '--format', 'json')
        self.assertEqual(0, code)
        self.assertEqual('', errors)
        self.assert_valid(json.loads(output))

    def test_cli_document_defect_returns_one_and_keeps_diagnostics(self):
        self.write('README.md', '# Entrada\n[Ausente](docs/missing.md)\n')
        code, output, errors = self.cli('--links-only', '--format', 'json')
        self.assertEqual(1, code)
        self.assertEqual('', errors)
        self.assert_finding(json.loads(output), 'docs/missing.md')

    def test_cli_configuration_error_returns_two(self):
        contract = self.write('docs/documentation-contract.json', '{')
        code, output, errors = self.cli('--contract', str(contract), '--format', 'json')
        self.assertEqual(2, code)
        self.assertTrue(output.strip() or errors.strip())

    def test_cli_zero_discovery_returns_two_instead_of_success(self):
        self.files = []
        code, output, errors = self.cli('--links-only', '--format', 'json')
        self.assertEqual(2, code)
        self.assertTrue(output.strip() or errors.strip())

    def test_cli_exact_json_inventory_works_without_git_discovery(self):
        self.write('docs/guide.md', '# Guia\n')
        self.write('README.md', '# Entrada\n[Guia](docs/guide.md)\n')
        inventory = self.write('fixture-files.json', json.dumps(list(self.files)))
        with patch.object(validator, 'git', side_effect=AssertionError('Git must not be called')):
            code, output, errors = self.cli(
                '--files-from', str(inventory), '--links-only', '--format', 'json',
                expect_discovery=False,
            )
        self.assertEqual(0, code)
        self.assertEqual('', errors)
        report = json.loads(output)
        self.assert_valid(report)
        self.assertEqual(2, report['totals']['documents'])
        self.assertEqual(1, report['totals']['markdown_links'])

    def test_cli_exact_inventory_requires_links_only_without_discovery(self):
        inventory = self.write('fixture-files.json', json.dumps(list(self.files)))
        with patch.object(validator, 'git', side_effect=AssertionError('Git must not be called')):
            code, output, errors = self.cli(
                '--files-from', str(inventory), '--format', 'json',
                expect_discovery=False,
            )
        self.assertEqual(2, code)
        self.assertTrue(output.strip() or errors.strip())


if __name__ == '__main__':
    suite = unittest.defaultTestLoader.loadTestsFromTestCase(DocumentationValidationTests)
    if suite.countTestCases() == 0:
        raise SystemExit(2)
    outcome = unittest.TextTestRunner(verbosity=2).run(suite)
    raise SystemExit(0 if outcome.wasSuccessful() else 1)
