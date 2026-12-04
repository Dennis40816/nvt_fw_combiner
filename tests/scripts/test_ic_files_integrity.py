# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Exercise rule-scoped preservation and refuse missing or contradictory proof."""
from __future__ import annotations

import copy
import importlib
from pathlib import Path

import pytest

ROOT = Path(__file__).resolve().parents[2]
FILE = 'ic/nt51926.yaml'
BINDING = 'nt51926-ctrlram-replace-fw141-runtime-single@nt51926-ctrlram-fw141-tp-work-240k'


@pytest.fixture
def checker(monkeypatch):
    monkeypatch.syspath_prepend(str(ROOT / 'scripts'))
    return importlib.import_module('check_ic_files')


@pytest.fixture(params=[False, True], ids=['jsonschema', 'fallback'])
def route(checker, request):
    tree = checker.Tree(checker.HERE, request.param)
    binding = next(b for b in tree.documents[FILE]['rules'] if b['id'] == BINDING)
    return tree, binding, binding['plan-bindings'][0]


def test_valid_declaration_preserves_named_inputs_and_stage(checker, route):
    tree, binding, link = route
    result = checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)
    item = next(i for i in result['integrity'] if i['id'] == 'header-crc')
    assert item['kind'] == 'preserve'
    assert item['sources'] == ['reference-base']
    assert item['processor-stages'] == ['nt51926-fw141-single-runtime-combiner']
    checker.fallback_schema_check(link['integrity'][0], checker.read(checker.HERE / 'schema/ic.schema.json')['$defs']['integrityFact'] | {'$defs': checker.read(checker.HERE / 'schema/ic.schema.json')['$defs']})


def test_declaration_without_same_route_proof_is_refused(checker, route):
    tree, binding, link = route
    binding['id'] = 'no-accepted-host-plan'
    with pytest.raises(ValueError, match='No same-route built-in profile'):
        checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)


def test_wrong_stage_disposition_is_refused(checker, route, monkeypatch):
    tree, binding, link = route
    documents = copy.deepcopy(checker.builtin_documents())
    profile = next(p for p in documents if isinstance(p, dict) and p.get('profileId') == BINDING.split('@')[0])
    profile['processorStages'][0]['integrityDisposition'] = 'none'
    monkeypatch.setattr(checker, 'builtin_documents', lambda: documents)
    with pytest.raises(ValueError, match='Wrong stage integrityDisposition'):
        checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)


def test_wrong_processor_range_is_refused(checker, route):
    tree, binding, link = route
    layout = tree.layout(FILE, link['layout'])
    stage = next(i for i in layout['integrity'] if i['id'] == 'nt51926-fw141-single-runtime-combiner')
    run = tree.invocations[stage['run']]
    run['may-write'].pop()
    with pytest.raises(ValueError, match='Processor may-write ranges differ'):
        checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)


@pytest.mark.parametrize('field,value,message', [
    ('sources', ['ctrlram-source'], 'sources differ'),
    ('processor-stages', [], 'stages differ'),
    ('write-locations', [], 'location differs'),
])
def test_declaration_must_match_exact_provenance(checker, route, field, value, message):
    tree, binding, link = route
    link['integrity'][0][field] = value
    with pytest.raises(ValueError, match=message):
        checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)


def test_saved_rule_layout_retains_unknown_without_binding(checker, route):
    tree, binding, link = route
    checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)
    layout = tree.layout(FILE, link['layout'])
    assert next(i for i in layout['integrity'] if i['id'] == 'header-crc')['kind'] == 'unknown'
    unaccepted = copy.deepcopy(link)
    unaccepted.pop('integrity')
    result = checker.integrity_checks.effective_layout(checker, tree, FILE, binding, unaccepted)
    assert next(i for i in result['integrity'] if i['id'] == 'header-crc')['kind'] == 'unknown'


def test_preservation_cannot_be_declared_on_raw_layout(checker, route):
    tree, binding, link = route
    next(i for i in tree.layout(FILE, link['layout'])['integrity'] if i['id'] == 'header-crc')['kind'] = 'preserve'
    with pytest.raises(ValueError, match='requires a rule/layout/plan binding'):
        checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)


def test_general_replace_mapping_must_match_region_access_policy(checker):
    tree = checker.Tree(checker.HERE)
    binding = next(b for b in tree.documents[FILE]['rules'] if b['id'].split('@')[0] == 'nt51926-general-replace-dp-single-candidate')
    link = binding['plan-bindings'][0]
    raw = next(i for i in tree.layout(FILE, link['layout'])['integrity'] if i['id'] == 'header-crc')
    declaration = copy.deepcopy(raw) | {'kind': 'preserve'}
    sources, stages = checker.integrity_checks.proof(checker, tree, FILE, binding, link, declaration)
    assert sources == ['reference-base']
    assert stages == []
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    plan['user-mappings'][0]['allowed-regions'].append('flash-image')
    with pytest.raises(ValueError, match='Mapping access differs'):
        checker.integrity_checks.proof(checker, tree, FILE, binding, link, declaration)


def test_check_integrity_requires_the_exact_binding_proof(checker, route):
    tree, binding, link = route
    layout = tree.layout(FILE, link['layout'])
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    context = FILE + ':' + link['layout']
    tree.check_integrity(layout, plan, context, FILE, binding, link)
    effective = checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)
    with pytest.raises(ValueError, match='Preservation requires accepted rule/layout/plan proof'):
        tree.check_integrity(effective, plan, context)


def test_declared_stage_must_actually_execute(checker, route):
    tree, binding, link = route
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    plan['steps'] = []
    with pytest.raises(ValueError, match='Declared processor stage is not executed'):
        checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)


@pytest.fixture(scope='module')
def route_checker():
    import sys
    sys.path.insert(0, str(ROOT / 'scripts'))
    return importlib.import_module('check_ic_files')

@pytest.fixture(scope='module')
def route_baseline(route_checker):
    return route_checker.Tree(route_checker.HERE)

@pytest.mark.parametrize('ic', ['nt51919', 'nt51929', 'nt51932'])
def test_bank_projection_resolves_declared_template_instances(route_checker, route_baseline, ic):
    profile = next(p for p in route_checker.builtin_documents()
                   if isinstance(p, dict) and p.get('profileId') and ic + '-ab-merge-512k' in p.get('mapBinding', {}).get('mapIds', []))
    layout = route_baseline.layout('ic/nt51929.yaml', ic + '-ab-merge-512k-ab-merge-ic-count1')
    for regions in route_checker.builtin_regions(profile, layout):
        assert regions['tpa-code']['start'] == 0x7000
        assert regions['tpb-code']['start'] == 0x47000
        assert regions['tpa-code']['length'] == regions['tpb-code']['length'] == 0x39000
        for view in profile['views']:
            if view['viewId'] in {'tp-a-source', 'tp-b-source'}:
                assert route_checker.builtin_view_range(view, regions) == (view['spaceId'], 0x7000, 0x40000)

def test_bank_projection_refuses_incomplete_identity_binding(route_checker, route_baseline, monkeypatch):
    documents = copy.deepcopy(route_checker.builtin_documents())
    profile = next(p for p in documents if isinstance(p, dict) and p.get('profileId') == 'nt51929-ab-merge')
    family = next(p for p in documents if isinstance(p, dict) and p.get('familyId') == profile['mapBinding']['familyId'])
    family['regionSets'][0]['regionInstances'][0]['resolvedRegionIds'].pop()
    monkeypatch.setattr(route_checker, 'builtin_documents', lambda: documents)
    layout = route_baseline.layout('ic/nt51929.yaml', 'nt51929-ab-merge-512k-ab-merge-ic-count1')
    with pytest.raises(ValueError, match='Bank template bindings'):
        route_checker.builtin_regions(profile, layout)

def new_routes():
    import json
    policy = json.loads((ROOT / 'docs/contracts/canonical-capability-policy-v1.json').read_text(encoding='utf-8-sig'))
    return [r['routeId'] for r in policy['routes'] if
            (r['workflowId'] == 'ab-merge' and r['icId'] in {'NT51919', 'NT51929', 'NT51932', 'NT51950', 'NT51951'})
            or (r['workflowId'] == 'ctrlram-replace' and r['icId'] in {'NT51950', 'NT51951'}
                and '-ctrlram-fw' in r['mapVariant'])]


def selected(tree, route_id):
    row = next(r for r in tree.routes['routes'] if r.get('routeId') == route_id)
    for selection in row['selections']:
        file = selection['file']
        binding = next(b for b in tree.documents[file]['rules'] if b['id'] == selection['binding'])
        link = next(l for l in binding['plan-bindings'] if l['layout'] == selection['layout'] and l['plan'] == selection['plan'])
        yield file, binding, link


@pytest.mark.parametrize('route_id', new_routes())
def test_every_new_route_has_rule_scoped_proof_and_unknown_base(route_checker, route_baseline, route_id):
    for file, binding, link in selected(route_baseline, route_id):
        result = route_checker.integrity_checks.effective_layout(route_checker, route_baseline, file, binding, link)
        assert next(i for i in result['integrity'] if i['id'] == 'header-crc')['kind'] == 'preserve'
        assert next(i for i in route_baseline.layout(file, link['layout'])['integrity'] if i['id'] == 'header-crc')['kind'] == 'unknown'


@pytest.mark.parametrize('route_id', new_routes())
@pytest.mark.parametrize('fault', ['source', 'stage', 'boundary'])
def test_every_new_route_refuses_missing_source_stage_or_boundary(route_checker, route_baseline, route_id, fault):
    for index in range(len(list(selected(route_baseline, route_id)))):
        tree = copy.deepcopy(route_baseline)
        file, binding, link = list(selected(tree, route_id))[index]
        layout = tree.layout(file, link['layout'])
        plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
        if fault == 'source':
            if plan['initial']['kind'] == 'clone':
                plan['initial']['input'] = 'missing-source'
            else:
                next(s for s in plan['steps'] if s['kind'] == 'copy')['from']['space'] = 'missing-source'
        elif fault == 'stage':
            phase = next((phase for phase in ['pre', 'steps', 'post'] if any(s['kind'] == 'integrity' for s in plan[phase])), 'steps')
            victim = next((s for s in plan[phase] if s['kind'] == 'integrity'), plan[phase][0])
            plan[phase].remove(victim)
        elif plan['kind'] == 'ab-merge':
            next(s for s in plan['steps'] if s['kind'] == 'copy')['to']['length'] = '0x1'
        else:
            run = next(i['run'] for i in layout['integrity'] if 'run' in i and tree.invocations[i['run']]['kind'] != 'vendor-footer')
            tree.invocations[run]['may-write'][0]['length'] = '0x1'
        with pytest.raises(ValueError):
            route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)


@pytest.mark.parametrize('ic', ['nt51917', 'nt51919', 'nt51923', 'nt51926', 'nt51927', 'nt51928', 'nt51929', 'nt51932', 'nt51950', 'nt51951'])
def test_logical_general_merge_has_no_fixed_header_source_or_processor(route_checker, route_baseline, ic):
    profile = next(p for p in route_checker.builtin_documents() if isinstance(p, dict)
                   and p.get('profileId') == ic + '-general-merge-logical-candidate')
    assert profile['compilationContext'] == {'kind': 'logical-output'}
    assert profile['operations'] == profile['processorStages'] == []
    output = next(s for s in profile['spaces'] if s['kind'] == 'output-image')
    assert output['initializer'] == {'kind': 'blank', 'fillByte': 0}
    row = next(r for r in route_baseline.routes['routes'] if r.get('routeId') and r['ic'] == ic.upper() and '-general-merge-' in r['routeId'])
    for selection in row['selections']:
        layout = route_baseline.layout(selection['file'], selection['layout'])
        assert next(i for i in layout['integrity'] if i['id'] == 'header-crc')['kind'] == 'unknown'


def preserved_routes():
    import json
    policy = json.loads((ROOT / 'docs/contracts/canonical-capability-policy-v1.json').read_text(encoding='utf-8-sig'))
    return [r['routeId'] for r in policy['routes']
            if r['workflowId'] != 'general-merge'
            and not (r['workflowId'] == 'ctrlram-replace' and '-ab-merge-' in r['mapVariant'])
            and not (r['workflowId'] == 'standard-merge' and r['icId'] in {'NT51950', 'NT51951'})]


def test_exact_preserved_route_inventory():
    assert len(preserved_routes()) == 68


@pytest.mark.parametrize('route_id', preserved_routes())
def test_every_preserved_route_refuses_a_removed_named_source(route_checker, route_baseline, route_id):
    for index in range(len(list(selected(route_baseline, route_id)))):
        tree = copy.deepcopy(route_baseline)
        file, binding, link = list(selected(tree, route_id))[index]
        result = route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)
        assert next(i for i in result['integrity'] if i['id'] == 'header-crc')['kind'] == 'preserve'
        # A route declares its proof on the plan binding, or its rule file shares one across bindings.
        declaration = link['integrity'][0] if link.get('integrity') else tree.documents[file]['binding-integrity']['integrity']
        declaration['sources'].pop()
        with pytest.raises(ValueError, match='sources differ'):
            route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)
