import React, { createContext, ReactNode, useContext } from 'react';

interface RemotePathMappingApiContextValue {
  path: string;
  apiRoot?: string;
}

const RemotePathMappingApiContext =
  createContext<RemotePathMappingApiContextValue>({
    path: '/remotepathmapping',
  });

interface RemotePathMappingApiProviderProps {
  path: string;
  apiRoot?: string;
  children: ReactNode;
}

export function RemotePathMappingApiProvider({
  path,
  apiRoot,
  children,
}: RemotePathMappingApiProviderProps) {
  return (
    <RemotePathMappingApiContext.Provider value={{ path, apiRoot }}>
      {children}
    </RemotePathMappingApiContext.Provider>
  );
}

export function useRemotePathMappingApi() {
  return useContext(RemotePathMappingApiContext);
}

export function useRemotePathMappingApiPath() {
  return useRemotePathMappingApi().path;
}
