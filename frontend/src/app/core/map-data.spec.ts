import { afterEach, describe, expect, it, vi } from 'vitest';
import { MapDataService } from './map-data';

describe('MapDataService', () => {
  afterEach(() => vi.unstubAllGlobals());

  function stubFetch(ok = true) {
    const fetchMock = vi.fn(async (url: string) => ({
      ok,
      status: ok ? 200 : 404,
      json: async () =>
        url.includes('/colors')
          ? { colors: [], i18n: { de: {} } }
          : { id: url.split('/').pop(), logic: { territories: [], edges: [] } },
    }));
    vi.stubGlobal('fetch', fetchMock);
    return fetchMock;
  }

  it('loads the requested map once per id (ADR-0009)', async () => {
    const fetchMock = stubFetch();
    const service = new MapDataService();

    const antike = await service.load('antike');
    await service.load('antike');
    const classic = await service.load();

    expect(antike.map.id).toBe('antike');
    expect(classic.map.id).toBe('classic');
    expect(fetchMock.mock.calls.filter(([u]) => u === '/api/maps/antike')).toHaveLength(1);
  });

  it('does not cache a failed load', async () => {
    stubFetch(false);
    const service = new MapDataService();
    await expect(service.load('antike')).rejects.toThrow();

    stubFetch(true);
    expect((await service.load('antike')).map.id).toBe('antike');
  });
});
