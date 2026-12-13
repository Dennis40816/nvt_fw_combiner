# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Audit AB preservation copies against the existing V2 operation declarations."""
from __future__ import annotations


def audit(checker, tree, profile, layout, plan, regions, addressed, require, fail, file, binding):
    """Compare declarations only; do not execute or re-plan firmware operations."""
    # Preserve the existing bank owner and its diagnostic context before comparison.
    checker.check_bank_instances(layout, plan, file + ':' + layout['id'])
    views = {v['viewId']: v for v in profile['views']}
    spaces = {s['spaceId']: s for s in profile['spaces']}
    actual_regions = {r['id']: r for r in layout['regions']}
    runs = {i['id']: i['run'] for i in layout['integrity'] if 'run' in i}
    expected = sorted(profile['operations'], key=lambda o: o['sequence'])
    actual = [s for phase in ['pre', 'steps', 'post'] for s in plan[phase]
              if s['kind'] not in {'initialize', 'check-non-uniform'}]
    # Both format bindings share this declaration, even when LDC is not selected.
    # This allowance audits declarations only; it grants no publication authority.
    if (len(expected) == 10 and len(actual) == 15 and file == 'ic/nt51951.yaml'
            and binding['id'] in {'nt51951-ab-merge@nt51951-ab-merge-1024k',
                                  'nt51951-ab-merge@nt51951-ab-merge-1024k@format=desay'}
            and any(row.get('routeId') ==
                    'route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k'
                    and any(selection['file'] == file and selection['binding'] == binding['id']
                            and selection['rule'] == binding['rule']
                            and selection['layout'] == layout['id']
                            and selection['plan'] == plan['id'] for selection in row['selections'])
                    for row in tree.routes['routes'])):
        # Exact positions put the same-address pastes after TP overlays and before bank transport.
        present = {'fact': 'ldc-input', 'kind': 'present'}
        for index, (region, count, start, end) in enumerate([
                ('ldc-1ic-lsgn', 1, 0x41000, 0x42000),
                ('ldc-1ic-main', 1, 0x43000, 0x5E000),
                ('ldc-2ic-main', 2, 0x41000, 0x5E000),
                ('ldc-bk-main', None, 0xC0000, 0xD8000),
                ('ldc-bk-lsgn', None, 0xDF000, 0xE1000)], start=4):
            step = actual[index]
            require(step == {
                'kind': 'copy', 'id': 'copy-' + region,
                'when': present if count is None else [
                    present, {'fact': 'tp-ic-count', 'kind': 'equals', 'equals': count}],
                'overlap': 'replace-existing',
                'from': {'space': 'ldc-input', 'region': region},
                'to': {'space': 'output-image', 'region': region},
            }, 'AB LDC copy declaration or order differs' + fail)
            require(addressed(step['from'], actual_regions) == ('ldc-input', start, end)
                    and addressed(step['to'], actual_regions) == ('output-image', start, end),
                    'AB LDC copy boundaries differ' + fail)
        actual = actual[:4] + actual[9:]
    require(len(actual) == len(expected), 'AB operation count differs from built-in plan' + fail)
    require(not any(s['kind'] == 'initialize' for phase in ['steps', 'post'] for s in plan[phase]),
            'AB workspace initialized after pre phase' + fail)
    sources = set()
    for space in spaces.values():
        if space['kind'] != 'work-buffer':
            continue
        initializers = [s for phase in ['pre', 'steps', 'post'] for s in plan[phase]
                        if s['kind'] == 'initialize' and s['to'] == space['spaceId']]
        require(len(initializers) == 1, 'AB workspace initializer missing or duplicated' + fail)
        initial, actual_initial = space['initializer'], initializers[0]['initial']
        require(initial['kind'] == actual_initial['kind'], 'AB workspace initializer differs' + fail)
        if initial['kind'] == 'clone':
            require(initial['sourceSlotId'] == actual_initial.get('input'), 'AB workspace source differs' + fail)
            require(initial['sourceSlotId'] in {s['slotId'] for s in profile['inputSlots']},
                    'AB workspace has no named immutable input' + fail)
            sources.add(initial['sourceSlotId'])
        else:
            require(initial['kind'] == 'blank' and int(actual_initial['fill'], 16) == initial['fillByte'],
                    'AB workspace fill differs' + fail)
    for index, operation in enumerate(expected):
        step = actual[index]
        require(step.get('id') == operation['operationId'], 'AB operation order differs' + fail)
        kind = operation['kind']
        if kind == 'run-processor':
            require(step['kind'] == 'integrity' and not step.get('when')
                    and step['run'] == runs[operation['processorStageId']], 'AB stage execution differs' + fail)
            continue
        require(kind in {'copy-range', 'transform-scalar'}, 'Unsupported AB operation' + fail)
        require(step['kind'] == ('copy' if kind == 'copy-range' else 'transform'), 'AB writer kind differs' + fail)
        source, target = views[operation['sourceViewId']], views[operation['targetViewId']]
        require(addressed(step['from'], actual_regions) == checker.builtin_view_range(source, regions)
                and addressed(step['to'], actual_regions) == checker.builtin_view_range(target, regions),
                'AB copy/transform boundaries or source differ from built-in plan' + fail)
        require(step.get('overlap') == operation['overlapPolicy'], 'AB overlap differs' + fail)
        if step.get('when'):
            require(kind == 'copy-range' and spaces[source['spaceId']]['kind'] == 'input-artifact'
                    and step['when'] == {'fact': spaces[source['spaceId']]['slotId'], 'kind': 'present'},
                    'Unsupported conditional AB writer' + fail)
        if kind == 'copy-range' and spaces[source['spaceId']]['kind'] == 'input-artifact':
            sources.add(spaces[source['spaceId']]['slotId'])
        if kind == 'transform-scalar':
            addend = operation['addend']
            require(operation['widthBytes'] == 4 and operation['byteOrder'] == 'little'
                    and operation['valueInterpretation'] == 'unsigned' and operation['overflowPolicy'] == 'reject'
                    and step['encoding'] == 'u32le' and addend['kind'] == 'region-instance-delta',
                    'Unsupported AB relocation contract' + fail)
            source = step['addend-source']
            require(source['source-region-instance'] == addend['sourceRegionInstanceId']
                    and source['target-region-instance'] == addend['targetRegionInstanceId'],
                    'AB relocation identity differs' + fail)
    return sources
