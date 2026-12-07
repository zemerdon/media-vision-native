import React, { createContext, ReactNode, useContext } from 'react';

export type AutoTaggingDomain = 'series' | 'movie';

interface AutoTaggingApiContextValue {
  path: string;
  apiRoot?: string;
  domain: AutoTaggingDomain;
}

const AutoTaggingApiContext = createContext<AutoTaggingApiContextValue>({
  path: '/autoTagging',
  domain: 'series',
});

interface AutoTaggingApiProviderProps extends AutoTaggingApiContextValue {
  children: ReactNode;
}

export function AutoTaggingApiProvider({
  path,
  apiRoot,
  domain,
  children,
}: AutoTaggingApiProviderProps) {
  return (
    <AutoTaggingApiContext.Provider value={{ path, apiRoot, domain }}>
      {children}
    </AutoTaggingApiContext.Provider>
  );
}

export function useAutoTaggingApi() {
  return useContext(AutoTaggingApiContext);
}
