const ui = require('./ui');

module.exports = function partnerFromHome(home) {
    const pair = home.pair;
    if (!pair) return null;
    const partnerIsFirst = pair.firstUserId !== home.userId;
    const name = (pair.partnerNickname || (partnerIsFirst ? pair.firstName : pair.secondName)) || '伙伴';
    return {
        name,
        initial: Array.from(name)[0],
        avatar: partnerIsFirst ? pair.firstAvatar : pair.secondAvatar,
        acceptedAt: ui.dateTime(pair.acceptedAt),
        togetherDate: pair.togetherDate
    };
};
