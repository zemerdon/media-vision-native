interface QueueRemovalOptions {
  removalMethod: 'changeCategory' | 'ignore' | 'removeFromClient';
  blocklistMethod: 'blocklistAndSearch' | 'blocklistOnly' | 'doNotBlocklist';
}

export const defaultQueueRemovalOptions: QueueRemovalOptions = {
  removalMethod: 'removeFromClient',
  blocklistMethod: 'doNotBlocklist',
};

export default QueueRemovalOptions;
