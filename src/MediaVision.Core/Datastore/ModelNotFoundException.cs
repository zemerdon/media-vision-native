using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Datastore
{
    public class ModelNotFoundException : MediaVisionException
    {
        public ModelNotFoundException(Type modelType, int modelId)
            : base("{0} with ID {1} does not exist", modelType.Name, modelId)
        {
        }
    }
}
