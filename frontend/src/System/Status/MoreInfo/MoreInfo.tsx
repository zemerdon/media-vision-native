import React from 'react';
import DescriptionList from 'Components/DescriptionList/DescriptionList';
import DescriptionListItemDescription from 'Components/DescriptionList/DescriptionListItemDescription';
import DescriptionListItemTitle from 'Components/DescriptionList/DescriptionListItemTitle';
import FieldSet from 'Components/FieldSet';
import translate from 'Utilities/String/translate';

function MoreInfo() {
  return (
    <FieldSet legend={translate('MoreInfo')}>
      <DescriptionList>
        <DescriptionListItemTitle>
          {translate('Application')}
        </DescriptionListItemTitle>
        <DescriptionListItemDescription>
          Media Vision
        </DescriptionListItemDescription>

        <DescriptionListItemTitle>
          {translate('Series')}
        </DescriptionListItemTitle>
        <DescriptionListItemDescription>
          Independent Series manager
        </DescriptionListItemDescription>

        <DescriptionListItemTitle>
          {translate('Movies')}
        </DescriptionListItemTitle>
        <DescriptionListItemDescription>
          Independent Movies manager
        </DescriptionListItemDescription>
      </DescriptionList>
    </FieldSet>
  );
}

export default MoreInfo;
