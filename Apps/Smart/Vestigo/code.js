class Vestigo
{
    fetch(args) {
        let headers = {};
        let token = args.properties['apikey'];
        if (token)
            headers['Authorization'] = 'Bearer ' + token;

        let result = args.fetch({ url: 'api/v1/widget', headers: headers });
        if (result.status === 401)
            throw token ? 'Invalid API Token' : 'No API Token';
        if (!result.success || isNaN(result.data?.week_hours))
            throw 'Not a Vestigo server, or it is offline';
        return result.data;
    }

    hours(value) {
        return Math.round(value * 10) / 10 + 'h';
    }

    status(args) {
        let data = this.fetch(args);
        let stats = [
            ['This Week', this.hours(data.week_hours)],
            ['Streak', data.streak_days + (data.streak_days === 1 ? ' day' : ' days')]
        ];
        if (args.size.indexOf('large') >= 0) {
            stats.push(['Total', this.hours(data.lifetime_hours)]);
            stats.push(['Games', data.games]);
        }
        return args.liveStats(stats);
    }

    test(args) {
        return isNaN(this.fetch(args).lifetime_hours) === false;
    }
}
