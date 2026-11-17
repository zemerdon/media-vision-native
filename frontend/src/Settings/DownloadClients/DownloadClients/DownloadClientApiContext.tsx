import React, { createContext, ReactNode, useContext } from 'react';

interface DownloadClientApiContextValue {
  path: string;
  apiRoot?: string;
}

const DownloadClientApiContext = createContext<DownloadClientApiContextValue>({
  path: '/downloadclient',
});

interface DownloadClientApiProviderProps {
  path: string;
  apiRoot?: string;
  children: ReactNode;
}

export function DownloadClientApiProvider({
  path,
  apiRoot,
  children,
}: DownloadClientApiProviderProps) {
  return (
    <DownloadClientApiContext.Provider value={{ path, apiRoot }}>
      {children}
    </DownloadClientApiContext.Provider>
  );
}

export function useDownloadClientApi() {
  return useContext(DownloadClientApiContext);
}

export function useDownloadClientApiPath() {
  return useDownloadClientApi().path;
}
