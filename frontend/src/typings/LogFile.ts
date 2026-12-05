import ModelBase from 'App/ModelBase';

interface LogFile extends ModelBase {
  filename: string;
  size?: number;
  lastWriteTime: string;
  contentsUrl: string;
  downloadUrl: string;
}

export default LogFile;
