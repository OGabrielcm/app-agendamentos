import argparse
import hashlib
import html
import json
import posixpath
import re
import subprocess
import sys
import unicodedata
from pathlib import Path
from urllib.parse import unquote, urlsplit


class ConfigurationError(ValueError):
    pass


def git(root, *arguments):
    result = subprocess.run(['git', '-C', str(root), *arguments], capture_output=True)
    if result.returncode:
        raise ConfigurationError('Git discovery or snapshot proof failed: ' + result.stderr.decode('utf-8', errors='replace').strip())
    return result.stdout


def list_files(root):
    present = set(git(root, 'ls-files', '--cached', '--others', '--exclude-standard', '-z').decode('utf-8').split('\0'))
    deleted = set(git(root, 'ls-files', '--deleted', '-z').decode('utf-8').split('\0'))
    return sorted(present - deleted - {''})


def relative_path(value):
    if not isinstance(value, str) or not value or '\\' in value or '\0' in value:
        raise ConfigurationError('Paths must be nonempty relative POSIX strings')
    if value.startswith('/') or re.match(r'^[A-Za-z]:', value):
        raise ConfigurationError('Absolute paths are not allowed: ' + value)
    normalized = posixpath.normpath(value)
    if normalized == '..' or normalized.startswith('../') or normalized != value or normalized == '.':
        raise ConfigurationError('Path must be normalized inside the repository: ' + value)
    return value


def error(path, line, code, message, target=''):
    return {'path': path, 'line': line, 'code': code, 'message': message, 'target': target}


def mask(value):
    return ''.join('\n' if character == '\n' else ' ' for character in value)


def prose(text, path, errors):
    lines = text.splitlines(keepends=True)
    output = []
    frontmatter = bool(lines and lines[0].strip() == '---')
    fence = None
    for number, line in enumerate(lines, 1):
        if frontmatter:
            output.append(mask(line))
            if number > 1 and line.strip() in ('---', '...'):
                frontmatter = False
            continue
        opening = re.match(r'^\s{0,3}(`{3,}|~{3,})(.*)$', line)
        if fence:
            output.append(mask(line))
            if opening and opening.group(1)[0] == fence[0] and len(opening.group(1)) >= fence[1] and not opening.group(2).strip():
                fence = None
            continue
        if opening:
            fence = (opening.group(1)[0], len(opening.group(1)))
            output.append(mask(line))
        else:
            output.append(line)
    if frontmatter:
        errors.append(error(path, 1, 'frontmatter', 'Unterminated frontmatter'))
    result = re.sub(r'<!--[\s\S]*?-->', lambda match: mask(match.group()), ''.join(output))
    return result


def inline_prose(text):
    return re.sub(r'(?<!`)(`+)(?!`)([\s\S]*?)(?<!`)\1(?!`)', lambda match: mask(match.group()), text)


def escaped(text, position):
    count = 0
    position -= 1
    while position >= 0 and text[position] == '\\':
        count += 1
        position -= 1
    return bool(count % 2)


def closing_bracket(text, start):
    depth = 1
    for index in range(start + 1, len(text)):
        if escaped(text, index):
            continue
        if text[index] == '[':
            depth += 1
        elif text[index] == ']':
            depth -= 1
            if depth == 0:
                return index
    return None


def closing_parenthesis(text, start):
    depth = 1
    quote = None
    angled = False
    for index in range(start + 1, len(text)):
        character = text[index]
        if escaped(text, index):
            continue
        if angled:
            if character == '>':
                angled = False
            continue
        if quote:
            if character == quote:
                quote = None
            continue
        if character == '<':
            angled = True
        elif character in ('"', "'") and text[index - 1].isspace():
            quote = character
        elif character == '(':
            depth += 1
        elif character == ')':
            depth -= 1
            if depth == 0:
                return index
    return None


def destination(body):
    body = body.strip()
    if not body:
        return ''
    if body.startswith('<'):
        end = next((index for index in range(1, len(body)) if body[index] == '>' and not escaped(body, index)), None)
        if end is None:
            raise ValueError('Unterminated angle destination')
        value, suffix = body[1:end], body[end + 1:].strip()
    else:
        end = next((index for index, character in enumerate(body) if character.isspace() and not escaped(body, index)), len(body))
        value, suffix = body[:end], body[end:].strip()
    if suffix and not re.fullmatch(r'"(?:\\.|[^"\\])*"|\x27(?:\\.|[^\x27\\])*\x27|\((?:\\.|[^\\])*\)', suffix, re.DOTALL):
        raise ValueError('Unsupported destination or title; use <...> or percent encoding for spaces')
    return html.unescape(re.sub(r'\\([!"#$%&\x27()*+,\-./:;<=>?@\[\\\]^_`{|}~ ])', r'\1', value))


def reference_label(value):
    return ' '.join(value.split()).casefold()


def extract_links(text, path, errors, depth=0):
    if depth >= 32:
        errors.append(error(path, 1, 'link-syntax', 'Link labels exceed the supported nesting limit'))
        return []
    text = inline_prose(prose(text, path, errors))
    definitions = {}
    links = []
    for match in re.finditer(r'(?m)^ {0,3}\[([^\]\n]+)\]:[ \t]*(.+)$', text):
        label = reference_label(match.group(1))
        line = text.count('\n', 0, match.start()) + 1
        try:
            value = destination(match.group(2))
            if label in definitions:
                errors.append(error(path, line, 'reference-duplicate', 'Duplicate reference definition', label))
            definitions[label] = value
            links.append(('markdown', value, line))
        except ValueError as failure:
            errors.append(error(path, line, 'link-syntax', str(failure), match.group(2)))
    text = re.sub(r'(?m)^ {0,3}\[[^\]\n]+\]:[^\n]*', lambda match: mask(match.group()), text)
    index = 0
    while index < len(text):
        if text[index] != '[' or escaped(text, index):
            index += 1
            continue
        line = text.count('\n', 0, index) + 1
        if text.startswith('[[', index):
            end = text.find(']]', index + 2)
            if end < 0 or '\n' in text[index:end]:
                errors.append(error(path, line, 'wiki-syntax', 'Unterminated wikilink'))
                index += 2
                continue
            links.append(('wiki', text[index + 2:end].split('|', 1)[0].strip(), line))
            index = end + 2
            continue
        end = closing_bracket(text, index)
        if end is None:
            index += 1
            continue
        label = text[index + 1:end]
        if '[' in label:
            nested_errors = []
            for nested_kind, nested_value, nested_line in extract_links(label, path, nested_errors, depth + 1):
                links.append((nested_kind, nested_value, line + nested_line - 1))
            for nested_error in nested_errors:
                nested_error['line'] += line - 1
                errors.append(nested_error)
        after = end + 1
        if after < len(text) and text[after] == '(':
            closing = closing_parenthesis(text, after)
            if closing is None:
                errors.append(error(path, line, 'link-syntax', 'Unterminated inline destination'))
                index = after + 1
                continue
            try:
                links.append(('markdown', destination(text[after + 1:closing]), line))
            except ValueError as failure:
                errors.append(error(path, line, 'link-syntax', str(failure), text[after + 1:closing]))
            index = closing + 1
        elif after < len(text) and text[after] == '[':
            closing = closing_bracket(text, after)
            if closing is None:
                errors.append(error(path, line, 'reference-syntax', 'Unterminated reference label'))
                index = after + 1
                continue
            key = reference_label(text[after + 1:closing] or label)
            if key not in definitions:
                errors.append(error(path, line, 'reference-missing', 'Undefined reference', key))
            else:
                links.append(('markdown', definitions[key], line))
            index = closing + 1
        else:
            key = reference_label(label)
            if key in definitions:
                links.append(('markdown', definitions[key], line))
            index = after
    for match in re.finditer(r'<a\b[^>]*\bhref\s*=\s*(["\x27])(.*?)\1', text, re.IGNORECASE | re.DOTALL):
        links.append(('markdown', match.group(2), text.count('\n', 0, match.start()) + 1))
    return links


def heading_ids(text, path, errors):
    text = prose(text, path, errors)
    ids = set()
    seen = {}
    lines = text.splitlines()
    for index, line in enumerate(lines):
        match = re.match(r'^ {0,3}#{1,6}[ \t]+(.+?)(?:[ \t]+#+)?[ \t]*$', line)
        heading = match.group(1) if match else None
        if heading is None and index + 1 < len(lines) and line.strip() and re.fullmatch(r' {0,3}(?:=+|-+)[ \t]*', lines[index + 1]):
            heading = line.strip()
        if heading is not None:
            heading = re.sub(r'\[([^\]]+)\]\([^)]*\)', r'\1', heading)
            heading = unicodedata.normalize('NFC', html.unescape(re.sub(r'<[^>]*>', '', heading))).lower()
            slug = ''.join(character for character in heading if unicodedata.category(character)[0] in 'LMN' or character in '_ -').replace(' ', '-')
            number = seen.get(slug, 0)
            candidate = slug if number == 0 else slug + '-' + str(number)
            while candidate in ids:
                number += 1
                candidate = slug + '-' + str(number)
            seen[slug] = number + 1
            ids.add(candidate)
        for anchor in re.finditer(r'<(?:a|h[1-6])\b[^>]*\b(?:id|name)\s*=\s*(["\x27])(.*?)\1', line, re.IGNORECASE):
            ids.add(anchor.group(2))
        block = re.search(r'\s\^([A-Za-z0-9-]+)\s*$', line)
        if block:
            ids.add('^' + block.group(1))
    return ids


def resolve_link(path, kind, value, files):
    if re.match(r'^[A-Za-z]:[\\/]', value) or value.lower().startswith('file:'):
        raise ValueError('Machine-local destinations are not portable')
    if kind == 'wiki':
        name, separator, fragment = value.partition('#')
        name = unquote(name)
        fragment = unquote(fragment) if separator else ''
        if not name:
            return path, fragment, False
        if '\\' in name or name.startswith('/') or '..' in name.split('/'):
            raise ValueError('Wikilinks must stay inside their vault')
        if not path.startswith('vault-app-agendamentos/'):
            raise ValueError('Wikilinks require vault-app-agendamentos context')
        suffix = name if name.lower().endswith('.md') else name + '.md'
        candidates = {candidate for candidate in files if candidate.startswith('vault-app-agendamentos/') and candidate.lower().endswith('.md') and (candidate == 'vault-app-agendamentos/' + suffix or candidate == posixpath.join(posixpath.dirname(path), suffix) or ('/' not in suffix and posixpath.basename(candidate) == suffix))}
        if len(candidates) != 1:
            raise ValueError('Wikilink target is missing or ambiguous')
        return candidates.pop(), fragment, False
    url = urlsplit(value)
    if url.scheme or url.netloc:
        return '', '', True
    if re.search(r'%(?![0-9a-fA-F]{2})', url.path + url.fragment):
        raise ValueError('Invalid percent encoding')
    target = unquote(url.path)
    if '\\' in target or '\0' in target:
        raise ValueError('Destination is not a portable repository path')
    target = posixpath.normpath(target.lstrip('/') if target.startswith('/') else posixpath.join(posixpath.dirname(path), target)) if target else path
    if target == '..' or target.startswith('../'):
        raise ValueError('Destination escapes the repository')
    return target, unquote(url.fragment), False


def scan_document(path, text, files, read_text, errors, totals):
    resolved = set()
    for kind, value, line in extract_links(text, path, errors):
        totals['wikilinks' if kind == 'wiki' else 'markdown_links'] += 1
        try:
            target, fragment, external = resolve_link(path, kind, value, files)
        except ValueError as failure:
            errors.append(error(path, line, 'link-target', str(failure), value))
            continue
        if external:
            totals['external_links'] += 1
            continue
        if target != '.' and target not in files and not any(candidate.startswith(target.rstrip('/') + '/') for candidate in files):
            errors.append(error(path, line, 'missing-target', 'Destination is absent from the repository inventory', target))
            continue
        resolved.add(target)
        if fragment:
            totals['fragments'] += 1
            if target not in files or not target.lower().endswith('.md'):
                errors.append(error(path, line, 'fragment-target', 'Fragments require a Markdown file', target))
                continue
            try:
                ids = heading_ids(read_text(target), target, errors)
                if fragment not in ids:
                    errors.append(error(path, line, 'missing-fragment', 'Fragment is absent from the target document', target + '#' + fragment))
            except (OSError, UnicodeError, ConfigurationError) as failure:
                errors.append(error(path, line, 'fragment-read', str(failure), target))
    return resolved


def counters():
    return {'documents': 0, 'markdown_links': 0, 'wikilinks': 0, 'fragments': 0, 'external_links': 0, 'frozen_documents': 0}


def unique_object(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ConfigurationError('Duplicate JSON key: ' + key)
        result[key] = value
    return result


def load_contract(path):
    try:
        value = json.loads(path.read_text(encoding='utf-8'), object_pairs_hook=unique_object)
    except (OSError, UnicodeError, json.JSONDecodeError) as failure:
        raise ConfigurationError('Cannot read documentation contract: ' + str(failure)) from failure
    if not isinstance(value, dict) or type(value.get('version')) is not int or value['version'] != 1:
        raise ConfigurationError('Documentation contract requires version 1')
    for name in ('documents', 'required', 'required_links', 'moves'):
        if not isinstance(value.get(name), list):
            raise ConfigurationError('Contract field must be a list: ' + name)
    if not value['documents'] or not value['required'] or not isinstance(value.get('entrypoints'), dict) or not value['entrypoints']:
        raise ConfigurationError('Contract documents, required paths and entrypoints cannot be empty')
    if 'statuses' in value:
        statuses = value['statuses']
        if not isinstance(statuses, list) or not statuses or any(not isinstance(name, str) or not name.strip() for name in statuses) or len(set(statuses)) != len(statuses):
            raise ConfigurationError('Contract statuses must be a nonempty list of unique nonempty strings')
    records = {}
    for record in value['documents']:
        if not isinstance(record, dict):
            raise ConfigurationError('Document records must be objects')
        path = relative_path(record.get('path'))
        if path in records:
            raise ConfigurationError('Duplicate inventory document: ' + path)
        for name in ('role', 'domain', 'status'):
            if not isinstance(record.get(name), str) or not record[name].strip():
                raise ConfigurationError('Document metadata must be a nonempty string: ' + path + ':' + name)
        if 'canonical' in record:
            relative_path(record['canonical'])
        if 'snapshot' in record:
            snapshot = record['snapshot']
            if not isinstance(snapshot, dict):
                raise ConfigurationError('Snapshot proof must be an object: ' + path)
            relative_path(snapshot.get('source_path'))
            if not isinstance(snapshot.get('source_sha'), str) or not isinstance(snapshot.get('sha256'), str) or not re.fullmatch(r'[0-9a-fA-F]{40}', snapshot['source_sha']) or not re.fullmatch(r'[0-9a-fA-F]{64}', snapshot['sha256']):
                raise ConfigurationError('Snapshot requires immutable full source SHA and SHA256: ' + path)
        records[path] = record
    for path in value['required']:
        relative_path(path)
    for path, limits in value['entrypoints'].items():
        relative_path(path)
        if not isinstance(limits, dict) or any(type(limits.get(name)) is not int or limits[name] <= 0 for name in ('max_lines', 'max_bytes')):
            raise ConfigurationError('Entrypoint limits must be positive integers: ' + path)
    for record in value['required_links'] + value['moves']:
        if not isinstance(record, dict):
            raise ConfigurationError('Reference and move records must be objects')
        relative_path(record.get('source'))
        relative_path(record.get('target'))
    for record in value['moves']:
        if type(record.get('compatibility')) is not bool:
            raise ConfigurationError('Move compatibility must be a boolean')
    return value, records


def validate(root, contract_path=None, links_only=False, files=None):
    root = Path(root).resolve()
    if not root.is_dir():
        raise ConfigurationError('Repository root does not exist')
    files = set(relative_path(path) for path in (list_files(root) if files is None else files))
    documents = sorted(path for path in files if path.lower().endswith('.md'))
    if not documents:
        raise ConfigurationError('No Markdown documents were discovered')
    contract, records = (None, {}) if links_only else load_contract(Path(contract_path) if contract_path is not None else root / 'docs/documentation-contract.json')
    errors = []
    totals = counters()
    totals['documents'] = len(documents)
    report = {'version': 1, 'totals': totals, 'errors': errors, 'frozen': [], 'inventory': []}
    cache = {}
    links = {}

    def read_bytes(path):
        candidate = (root / path).resolve()
        if not candidate.is_relative_to(root):
            raise OSError('Tracked destination resolves outside the repository: ' + path)
        return candidate.read_bytes()

    def read_text(path):
        if path not in cache:
            cache[path] = read_bytes(path).decode('utf-8')
        return cache[path]

    if contract:
        if not any(not records.get(path, {}).get('snapshot') for path in documents):
            errors.append(error(str(contract_path), 1, 'active-inventory-empty', 'At least one current Markdown document must be validated'))
        for path in sorted(set(documents) - set(records)):
            errors.append(error(path, 1, 'inventory-missing', 'Markdown document is absent from the contract inventory'))
        for path in sorted(set(records) - set(documents)):
            errors.append(error(path, 1, 'inventory-stale', 'Inventory record has no discovered Markdown document'))
        for path in contract['required']:
            if path not in files:
                errors.append(error(path, 1, 'required-missing', 'Required repository path is missing'))
        for path, limits in contract['entrypoints'].items():
            if path not in documents:
                errors.append(error(path, 1, 'entrypoint-missing', 'Required Markdown entrypoint is missing'))
                continue
            try:
                content = read_bytes(path)
                if len(content) > limits['max_bytes'] or len(content.decode('utf-8').splitlines()) > limits['max_lines']:
                    errors.append(error(path, 1, 'entrypoint-size', 'Entrypoint exceeds its configured line or byte budget'))
            except (OSError, UnicodeError) as failure:
                errors.append(error(path, 1, 'document-read', str(failure)))
        for path in sorted(records):
            record = records[path]
            report['inventory'].append({name: record[name] for name in ('path', 'role', 'domain', 'status')})
            if 'statuses' in contract and record['status'] not in contract['statuses']:
                errors.append(error(path, 1, 'status-unknown', 'Document status is not listed in the contract statuses', record['status']))
            target = record.get('canonical')
            if target is not None and target not in records:
                errors.append(error(path, 1, 'canonical-missing', 'Canonical target is absent from the document inventory', target))
            visited = {path}
            while target in records:
                if target in visited:
                    errors.append(error(path, 1, 'canonical-cycle', 'Canonical references contain a cycle', target))
                    break
                visited.add(target)
                target = records[target].get('canonical')
    snapshot_trees = {}
    snapshot_cache = {}
    for path in documents:
        snapshot = records.get(path, {}).get('snapshot')
        try:
            text = read_text(path)
            if snapshot:
                digest = hashlib.sha256(read_bytes(path)).hexdigest()
                sha = snapshot['source_sha']
                source = snapshot['source_path']
                original = git(root, 'show', sha + ':' + source)
                if digest != snapshot['sha256'].lower() or hashlib.sha256(original).hexdigest() != digest:
                    errors.append(error(path, 1, 'snapshot-integrity', 'Snapshot differs from its declared digest or original Git source', source))
                    continue
                if sha not in snapshot_trees:
                    snapshot_trees[sha] = set(git(root, 'ls-tree', '-rz', '--name-only', sha).decode('utf-8').split('\0')) - {''}
                source_files = snapshot_trees[sha]
                if source not in source_files:
                    errors.append(error(path, 1, 'snapshot-source', 'Snapshot source is absent from its original tree', source))
                    continue

                def source_text(target):
                    key = (sha, target)
                    if key not in snapshot_cache:
                        snapshot_cache[key] = git(root, 'show', sha + ':' + target).decode('utf-8')
                    return snapshot_cache[key]

                legacy_errors = []
                legacy_totals = counters()
                legacy_totals['documents'] = 1
                scan_document(source, original.decode('utf-8'), source_files, source_text, legacy_errors, legacy_totals)
                report['frozen'].append({'path': path, 'source_path': source, 'source_sha': sha, 'sha256': digest, 'totals': legacy_totals, 'legacy_errors': legacy_errors})
                totals['frozen_documents'] += 1
            else:
                links[path] = scan_document(path, text, files, read_text, errors, totals)
        except (OSError, UnicodeError, ConfigurationError) as failure:
            errors.append(error(path, 1, 'document-read', str(failure)))
    if contract:
        for path, record in records.items():
            target = record.get('canonical')
            if target is not None and not record.get('snapshot') and target not in links.get(path, set()):
                errors.append(error(path, 1, 'canonical-link', 'Document does not link to its canonical target', target))
        for record in contract['required_links']:
            source, target = record['source'], record['target']
            if source not in links or target not in links[source]:
                errors.append(error(source, 1, 'required-link', 'Required current-document link is missing', target))
        for record in contract['moves']:
            source, target = record['source'], record['target']
            if target not in files:
                errors.append(error(source, 1, 'move-target', 'Move target is absent from the repository inventory', target))
            if record['compatibility']:
                if source not in files:
                    errors.append(error(source, 1, 'compatibility-source', 'Compatibility source is absent from the repository inventory', target))
                elif target not in links.get(source, set()):
                    errors.append(error(source, 1, 'compatibility-link', 'Compatibility document does not link to its move target', target))
            elif source in files:
                errors.append(error(source, 1, 'move-source', 'Move without compatibility still retains the original path', target))
    errors.sort(key=lambda item: (item['path'], item['line'], item['code'], item['target']))
    return report


def main(argv=None):
    parser = argparse.ArgumentParser(description='Validate the complete repository Markdown inventory and its version-1 documentation contract. Local links, images, reference links, vault wikilinks/aliases, Markdown fragments, ATX/Setext headings, explicit anchors and block IDs are checked; external URLs are counted without network access. Fenced/inline code, HTML comments and frontmatter are excluded. This is a documented subset, not a complete CommonMark or YAML renderer. Frozen sources require original Git provenance; their legacy links are reported separately and never certify current references.')
    parser.add_argument('--root', default='.', help='Repository root; default discovery requires Git and excludes ignored files')
    parser.add_argument('--contract', default='docs/documentation-contract.json', help='Version-1 JSON contract relative to root, or absolute')
    parser.add_argument('--links-only', action='store_true', help='Check all discovered links without inventory/entrypoint/canonical/snapshot rules, for baseline evidence')
    parser.add_argument('--files-from', help='JSON array of relative paths from an exact source inventory; allowed only with --links-only for git archive baselines')
    parser.add_argument('--format', choices=('text', 'json'), default='text', help='Diagnostic and inventory output format')
    arguments = parser.parse_args(argv)
    try:
        root = Path(arguments.root).resolve()
        files = None
        if arguments.files_from:
            if not arguments.links_only:
                raise ConfigurationError('--files-from requires --links-only')
            files = json.loads(Path(arguments.files_from).read_text(encoding='utf-8'))
            if not isinstance(files, list) or any(not isinstance(path, str) for path in files) or len(set(files)) != len(files):
                raise ConfigurationError('--files-from must contain a JSON array of unique relative path strings')
        contract = Path(arguments.contract)
        if not contract.is_absolute():
            contract = root / contract
        report = validate(root, contract, arguments.links_only, files)
    except (ConfigurationError, OSError, UnicodeError, json.JSONDecodeError) as failure:
        print('Configuration error: ' + str(failure), file=sys.stderr)
        return 2
    if arguments.format == 'json':
        print(json.dumps(report, ensure_ascii=False, sort_keys=True, indent=2))
    else:
        for item in report['errors']:
            print(f"{item['path']}:{item['line']}: {item['code']}: {item['message']} [{item['target']}]")
        print('Documentation totals: ' + json.dumps(report['totals'], sort_keys=True))
        for item in report['frozen']:
            print(f"Frozen provenance: {item['path']} <- {item['source_sha']}:{item['source_path']}; legacy errors={len(item['legacy_errors'])}, separate from current links")
        print('Current documentation errors: ' + str(len(report['errors'])))
    return 1 if report['errors'] else 0


if __name__ == '__main__':
    sys.exit(main())
