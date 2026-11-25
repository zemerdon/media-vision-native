using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Datastore
{
    public class ModelConflictException : MediaVisionException
    {
        public ModelConflictException(Type modelType, int modelId)
            : base("{0} with ID {1} cannot be modified", modelType.Name, modelId)
        {
        }

        public ModelConflictException(Type modelType, int modelId, string message)
            : base("{0} with ID {1} {2}", modelType.Name, modelId, message)
        {
        }
    }
}
