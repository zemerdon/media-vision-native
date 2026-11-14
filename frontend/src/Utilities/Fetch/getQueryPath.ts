import { apiRoot, urlBase } from 'Utilities/Fetch/fetchJson';

const getQueryPath = (path: string, apiRootOverride: string = apiRoot) => {
  return urlBase + apiRootOverride + path;
};

export default getQueryPath;
