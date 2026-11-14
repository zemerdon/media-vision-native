import React, { createContext, ReactNode, useContext } from 'react';

interface IndexerApiContextValue {
  path: string;
  apiRoot?: string;
}

const IndexerApiContext = createContext<IndexerApiContextValue>({
  path: '/indexer',
});

interface IndexerApiProviderProps {
  path: string;
  apiRoot?: string;
  children: ReactNode;
}

export function IndexerApiProvider({
  path,
  apiRoot,
  children,
}: IndexerApiProviderProps) {
  return (
    <IndexerApiContext.Provider value={{ path, apiRoot }}>
      {children}
    </IndexerApiContext.Provider>
  );
}

export function useIndexerApi() {
  return useContext(IndexerApiContext);
}

export function useIndexerApiPath() {
  return useIndexerApi().path;
}
